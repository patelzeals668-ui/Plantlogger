using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;

namespace PlantLogger.Infrastructure.Persistence;

public sealed class DatabaseConnectionTester : IDatabaseConnectionTester
{
    private readonly ILogger<DatabaseConnectionTester> _logger;

    public DatabaseConnectionTester(ILogger<DatabaseConnectionTester> logger)
    {
        _logger = logger;
    }

    public async Task<ConnectionTestResultDto> TestAsync(string connectionString, CancellationToken ct = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT 1";
            await cmd.ExecuteScalarAsync(ct);
            sw.Stop();
            return new ConnectionTestResultDto(true, "SQL Server connection successful.", (int)sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (SqlException ex)
        {
            sw.Stop();
            _logger.LogWarning(ex, "SQL Server connection test failed");
            return new ConnectionTestResultDto(false, GetSafeMessage(ex), (int)sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogWarning(ex, "Database connection test failed");
            return new ConnectionTestResultDto(false,
                "Database connection failed. Check the server instance, database access, and credentials.",
                (int)sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
    }

    private static string GetSafeMessage(SqlException exception) => exception.Number switch
    {
        18456 => "SQL Server rejected the credentials. Verify the authentication mode, username, and password.",
        2 or 53 or 26 or 40 or 258 => "SQL Server could not be reached. Verify the server instance and network availability.",
        _ => $"Database connection failed (SQL error {exception.Number}). Check server and database access."
    };
}
