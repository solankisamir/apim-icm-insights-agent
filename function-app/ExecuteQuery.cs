// --------------------------------------------------------------------------
//  <copyright file="ExecuteQuery.cs" company="Microsoft">
//      Copyright (c) Microsoft Corporation. All rights reserved.
//  </copyright>
// --------------------------------------------------------------------------

namespace KustoToolsFunctions;

using System.Text.Json;
using Kusto.Data.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

/// <summary>
/// Azure Function to execute KQL queries against APIM Kusto clusters.
/// </summary>
public class ExecuteQuery
{
    private readonly ILogger<ExecuteQuery> _logger;

    public ExecuteQuery(ILogger<ExecuteQuery> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Executes a KQL query against the specified database.
    /// </summary>
    /// <param name="req">HTTP request containing query and optional database parameter.</param>
    /// <returns>Query results as JSON.</returns>
    [Function("ExecuteQuery")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post")] HttpRequest req)
    {
        string requestBody;
        using (var reader = new StreamReader(req.Body))
        {
            requestBody = await reader.ReadToEndAsync();
        }

        QueryRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<QueryRequest>(requestBody, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Invalid JSON in request body");
            return new BadRequestObjectResult(new { error = "Invalid JSON format" });
        }

        if (string.IsNullOrWhiteSpace(request?.Query))
        {
            return new BadRequestObjectResult(new { error = "Query is required" });
        }

        var database = request.Database ?? "APIMProd";

        _logger.LogInformation("Executing query on database {Database}", database);

        try
        {
            using var client = KustoClientFactory.CreateQueryProvider(database);

            var results = new List<Dictionary<string, object?>>();
            using var dataReader = await client.ExecuteQueryAsync(
                database,
                request.Query,
                new ClientRequestProperties());

            while (dataReader.Read())
            {
                var row = new Dictionary<string, object?>();
                for (int i = 0; i < dataReader.FieldCount; i++)
                {
                    var value = dataReader.GetValue(i);
                    row[dataReader.GetName(i)] = value == DBNull.Value ? null : value;
                }

                results.Add(row);
            }

            _logger.LogInformation("Query returned {RowCount} rows", results.Count);

            return new OkObjectResult(new
            {
                success = true,
                database,
                rowCount = results.Count,
                data = results.Take(1000) // Limit results to prevent oversized responses
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing Kusto query on {Database}", database);
            return new ObjectResult(new
            {
                success = false,
                error = ex.Message
            })
            {
                StatusCode = 500
            };
        }
    }
}

/// <summary>
/// Request model for ExecuteQuery function.
/// </summary>
public record QueryRequest(string? Query, string? Database);
