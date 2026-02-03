// --------------------------------------------------------------------------
//  <copyright file="ListTables.cs" company="Microsoft">
//      Copyright (c) Microsoft Corporation. All rights reserved.
//  </copyright>
// --------------------------------------------------------------------------

namespace KustoToolsFunctions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

/// <summary>
/// Azure Function to list tables in APIM Kusto databases.
/// </summary>
public class ListTables
{
    private readonly ILogger<ListTables> _logger;

    public ListTables(ILogger<ListTables> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Lists all tables in the specified database.
    /// </summary>
    /// <param name="req">HTTP request with optional database query parameter.</param>
    /// <returns>List of table names.</returns>
    [Function("ListTables")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequest req)
    {
        var database = req.Query["database"].FirstOrDefault() ?? "APIMProd";

        _logger.LogInformation("Listing tables in database {Database}", database);

        try
        {
            using var client = KustoClientFactory.CreateAdminProvider(database);

            var tables = new List<string>();
            using var reader = await client.ExecuteControlCommandAsync(database, ".show tables");

            while (reader.Read())
            {
                tables.Add(reader.GetString(0));
            }

            _logger.LogInformation("Found {TableCount} tables in {Database}", tables.Count, database);

            return new OkObjectResult(new
            {
                database,
                tableCount = tables.Count,
                tables
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing tables in {Database}", database);
            return new ObjectResult(new { error = ex.Message })
            {
                StatusCode = 500
            };
        }
    }
}
