// --------------------------------------------------------------------------
//  <copyright file="SampleTableData.cs" company="Microsoft">
//      Copyright (c) Microsoft Corporation. All rights reserved.
//  </copyright>
// --------------------------------------------------------------------------

namespace KustoToolsFunctions;

using Kusto.Data.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

/// <summary>
/// Azure Function to sample data from APIM Kusto tables.
/// </summary>
public class SampleTableData
{
    private readonly ILogger<SampleTableData> _logger;
    private const int MaxSampleSize = 100;
    private const int DefaultSampleSize = 10;

    public SampleTableData(ILogger<SampleTableData> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Gets sample data from a specified table.
    /// Uses All("tablename") pattern for cross-cluster queries.
    /// </summary>
    /// <param name="req">HTTP request with table, optional database, and optional size query parameters.</param>
    /// <returns>Sample rows from the table.</returns>
    [Function("SampleTableData")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequest req)
    {
        var tableName = req.Query["table"].FirstOrDefault();
        var database = req.Query["database"].FirstOrDefault() ?? "APIMProd";
        var sampleSize = int.TryParse(req.Query["size"].FirstOrDefault(), out var size)
            ? Math.Min(size, MaxSampleSize)
            : DefaultSampleSize;

        if (string.IsNullOrWhiteSpace(tableName))
        {
            return new BadRequestObjectResult(new { error = "table parameter is required" });
        }

        // CRITICAL: Always use All() pattern for cross-cluster queries
        var query = $"All(\"{tableName}\") | take {sampleSize}";

        _logger.LogInformation(
            "Sampling {SampleSize} rows from table {Table} in {Database}",
            sampleSize, tableName, database);

        try
        {
            using var client = KustoClientFactory.CreateQueryProvider(database);

            var results = new List<Dictionary<string, object?>>();
            using var reader = await client.ExecuteQueryAsync(database, query, new ClientRequestProperties());

            while (reader.Read())
            {
                var row = new Dictionary<string, object?>();
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    var value = reader.GetValue(i);
                    row[reader.GetName(i)] = value == DBNull.Value ? null : value;
                }

                results.Add(row);
            }

            _logger.LogInformation("Sampled {RowCount} rows from table {Table}", results.Count, tableName);

            return new OkObjectResult(new
            {
                table = tableName,
                database,
                sampleSize = results.Count,
                data = results
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sampling table {Table} in {Database}", tableName, database);
            return new ObjectResult(new { error = ex.Message })
            {
                StatusCode = 500
            };
        }
    }
}
