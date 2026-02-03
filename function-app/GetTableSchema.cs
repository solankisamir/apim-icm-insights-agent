// --------------------------------------------------------------------------
//  <copyright file="GetTableSchema.cs" company="Microsoft">
//      Copyright (c) Microsoft Corporation. All rights reserved.
//  </copyright>
// --------------------------------------------------------------------------

namespace KustoToolsFunctions;

using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

/// <summary>
/// Azure Function to get table schema from APIM Kusto databases.
/// </summary>
public class GetTableSchema
{
    private readonly ILogger<GetTableSchema> _logger;

    public GetTableSchema(ILogger<GetTableSchema> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Gets the schema for a specified table.
    /// </summary>
    /// <param name="req">HTTP request with table and optional database query parameters.</param>
    /// <returns>Table schema as JSON.</returns>
    [Function("GetTableSchema")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequest req)
    {
        var tableName = req.Query["table"].FirstOrDefault();
        var database = req.Query["database"].FirstOrDefault() ?? "APIMProd";

        if (string.IsNullOrWhiteSpace(tableName))
        {
            return new BadRequestObjectResult(new { error = "table parameter is required" });
        }

        _logger.LogInformation("Getting schema for table {Table} in {Database}", tableName, database);

        try
        {
            using var client = KustoClientFactory.CreateAdminProvider(database);

            using var reader = await client.ExecuteControlCommandAsync(
                database,
                $".show table {tableName} schema as json");

            if (reader.Read())
            {
                // Column 0 is TableName, Column 1 is Schema JSON
                var schemaJson = reader.GetString(1);
                var schema = JsonSerializer.Deserialize<JsonElement>(schemaJson);

                _logger.LogInformation("Retrieved schema for table {Table}", tableName);

                return new OkObjectResult(new
                {
                    table = tableName,
                    database,
                    schema
                });
            }

            return new NotFoundObjectResult(new { error = $"Table '{tableName}' not found in {database}" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting schema for table {Table} in {Database}: {Message}", tableName, database, ex.Message);
            return new ObjectResult(new 
            { 
                error = ex.Message,
                table = tableName,
                database,
                exceptionType = ex.GetType().Name
            })
            {
                StatusCode = 500
            };
        }
    }
}
