using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using PlantLogger.Application.Interfaces;

namespace PlantLogger.Infrastructure.Persistence;

public sealed class BackupService : IBackupService
{
    private readonly Func<string> _connectionString;
    private readonly ILogger<BackupService> _logger;

    public BackupService(Func<string> connectionString, ILogger<BackupService> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public async Task BackupAsync(string destinationPath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
            throw new InvalidOperationException("Backup destination is required.");
        if (!destinationPath.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            destinationPath += ".bak";

        var dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var cs = _connectionString();
        var builder = new SqlConnectionStringBuilder(cs);
        var dbName = builder.InitialCatalog;

        await using var conn = new SqlConnection(cs);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandTimeout = 600;
        // Database name validated earlier; still quote safely
        cmd.CommandText = $"BACKUP DATABASE [{dbName.Replace("]", "]]")}] TO DISK = @path WITH FORMAT, INIT, NAME = N'PlantLogger backup';";
        cmd.Parameters.AddWithValue("@path", destinationPath);
        await cmd.ExecuteNonQueryAsync(ct);
        _logger.LogInformation("Database backup written to {Path}", destinationPath);
    }

    public async Task RestoreAsync(string sourcePath, CancellationToken ct = default)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Backup file not found.", sourcePath);

        var cs = _connectionString();
        var builder = new SqlConnectionStringBuilder(cs);
        var dbName = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        await using var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync(ct);

        await using (var setSingle = conn.CreateCommand())
        {
            setSingle.CommandText = $"ALTER DATABASE [{dbName.Replace("]", "]]")}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE";
            await setSingle.ExecuteNonQueryAsync(ct);
        }

        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 600;
            cmd.CommandText = $"RESTORE DATABASE [{dbName.Replace("]", "]]")}] FROM DISK = @path WITH REPLACE";
            cmd.Parameters.AddWithValue("@path", sourcePath);
            await cmd.ExecuteNonQueryAsync(ct);
            _logger.LogInformation("Database restored from {Path}", sourcePath);
        }
        finally
        {
            await using var multi = conn.CreateCommand();
            multi.CommandText = $"ALTER DATABASE [{dbName.Replace("]", "]]")}] SET MULTI_USER";
            await multi.ExecuteNonQueryAsync(ct);
        }
    }
}
