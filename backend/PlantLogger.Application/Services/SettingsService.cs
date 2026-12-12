using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;
using PlantLogger.Application.Validation;
using PlantLogger.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace PlantLogger.Application.Services;

public sealed class SettingsService
{
    private readonly ISecureConfigurationStore _store;
    private readonly IDatabaseConnectionTester _tester;
    private readonly IDatabaseMigrationService _migrations;
    private readonly IConnectionStringBuilder _csBuilder;
    private readonly ISettingsRepository _settingsRepo;
    private readonly IApplicationLogRepository _logs;
    private readonly IBackupService _backup;
    private readonly IDataLoggingService _logging;
    private readonly IEventPublisher _events;
    private readonly IPlcConfigurationRepository _plcRepo;
    private readonly ILogger<SettingsService> _logger;

    public const string KeyInterval = "LoggingIntervalSeconds";
    public const string KeyAutoStart = "AutoStartLogging";
    public const string KeyRetention = "RetentionDays";
    public const string KeyBackupLocation = "BackupLocation";
    public const string KeySetupComplete = "SetupComplete";

    public SettingsService(
        ISecureConfigurationStore store,
        IDatabaseConnectionTester tester,
        IDatabaseMigrationService migrations,
        IConnectionStringBuilder csBuilder,
        ISettingsRepository settingsRepo,
        IApplicationLogRepository logs,
        IBackupService backup,
        IDataLoggingService logging,
        IEventPublisher events,
        IPlcConfigurationRepository plcRepo,
        ILogger<SettingsService> logger)
    {
        _store = store;
        _tester = tester;
        _migrations = migrations;
        _csBuilder = csBuilder;
        _settingsRepo = settingsRepo;
        _logs = logs;
        _backup = backup;
        _logging = logging;
        _events = events;
        _plcRepo = plcRepo;
        _logger = logger;
    }

    public async Task<SetupStatusDto> GetSetupStatusAsync(CancellationToken ct = default)
    {
        var dbConfigured = await _store.HasDatabaseSettingsAsync(ct);
        var complete = await _store.LoadSettingAsync(KeySetupComplete, ct) == "true";
        if (!dbConfigured)
            return new SetupStatusDto(false, false, false, false, complete, null);

        string? connectionString;
        try
        {
            connectionString = await _store.GetConnectionStringAsync(_csBuilder, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Saved database configuration could not be loaded");
            return new SetupStatusDto(true, false, false, false, complete,
                "Saved database settings could not be read. Re-enter the database configuration.");
        }

        if (string.IsNullOrWhiteSpace(connectionString))
            return new SetupStatusDto(true, false, false, false, complete,
                "No usable database connection is configured. Re-enter the database configuration.");

        var connectionTest = await _tester.TestAsync(connectionString, ct);
        if (!connectionTest.Success)
            return new SetupStatusDto(true, false, false, false, complete, connectionTest.Message);

        IReadOnlyList<string> pendingMigrations;
        try
        {
            pendingMigrations = await _migrations.GetPendingMigrationsAsync(connectionString, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Database schema readiness check failed");
            return new SetupStatusDto(true, true, false, false, complete,
                "SQL Server is reachable, but database schema readiness could not be verified. Prepare the database again.");
        }

        if (pendingMigrations.Count > 0)
            return new SetupStatusDto(true, true, false, false, complete,
                "Database schema updates are required. Connect and prepare the database.");

        try
        {
            var plc = await _plcRepo.GetActiveAsync(ct);
            var plcConfigured = plc is not null &&
                                !string.Equals(plc.IpAddress, "0.0.0.0", StringComparison.Ordinal);
            return new SetupStatusDto(true, true, true, plcConfigured, complete, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Database schema is current but PLC configuration could not be loaded");
            return new SetupStatusDto(true, true, false, false, complete,
                "SQL Server is reachable, but the application schema could not be read. Prepare the database again.");
        }
    }

    public async Task<DatabaseSettingsDto?> GetDatabaseSettingsAsync(CancellationToken ct = default) =>
        await _store.LoadDatabaseSettingsAsync(ct);

    public async Task<ConnectionTestResultDto> TestDatabaseAsync(SaveDatabaseSettingsRequest request, CancellationToken ct = default)
    {
        var errors = Validators.ValidateDatabaseSettings(request);
        if (errors.Count > 0)
            return new ConnectionTestResultDto(false, string.Join(" ", errors), null, DateTime.UtcNow);

        var cs = await GetConnectionStringAsync(request, ct);
        return await _tester.TestAsync(cs, ct);
    }

    public async Task<ConnectionTestResultDto> TestConfiguredDatabaseAsync(CancellationToken ct = default)
    {
        var connectionString = await _store.GetConnectionStringAsync(_csBuilder, ct);
        if (string.IsNullOrWhiteSpace(connectionString))
            return new ConnectionTestResultDto(false, "No database connection has been configured.", null, DateTime.UtcNow);
        return await _tester.TestAsync(connectionString, ct);
    }

    public async Task SaveDatabaseSettingsAsync(SaveDatabaseSettingsRequest request, bool migrate, CancellationToken ct = default)
    {
        var errors = Validators.ValidateDatabaseSettings(request);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        var cs = await GetConnectionStringAsync(request, ct);
        var test = await _tester.TestAsync(cs, ct);
        if (!test.Success)
            throw new InvalidOperationException($"Database connection failed: {test.Message}");

        await _store.SaveSettingAsync("DatabaseMigrated", "false", ct);
        await _store.SaveDatabaseSettingsAsync(request, ct);

        if (migrate)
        {
            await _migrations.EnsureCreatedAndMigratedAsync(cs, ct);
            await _migrations.SeedAsync(ct);
            await _store.SaveSettingAsync("DatabaseMigrated", "true", ct);
        }

        _events.Publish("DATABASE_STATUS_CHANGED", new { connected = true });
    }

    public async Task CompleteSetupAsync(CancellationToken ct = default)
    {
        var status = await GetSetupStatusAsync(ct);
        if (!status.DatabaseConnected || !status.DatabaseMigrated)
            throw new InvalidOperationException(status.DatabaseError ?? "Prepare the database before completing setup.");
        await _store.SaveSettingAsync(KeySetupComplete, "true", ct);
    }

    private async Task<string> GetConnectionStringAsync(SaveDatabaseSettingsRequest request, CancellationToken ct)
    {
        if (request.AuthenticationMode == AuthenticationMode.SqlAuthentication &&
            string.IsNullOrEmpty(request.Password))
        {
            var saved = await _store.LoadDatabaseSettingsAsync(ct);
            var sameConfiguration = saved is not null &&
                                    saved.HasPassword &&
                                    saved.AuthenticationMode == request.AuthenticationMode &&
                                    string.Equals(saved.ServerInstance, request.ServerInstance, StringComparison.Ordinal) &&
                                    string.Equals(saved.DatabaseName, request.DatabaseName, StringComparison.Ordinal) &&
                                    string.Equals(saved.Username, request.Username, StringComparison.Ordinal);
            if (sameConfiguration)
            {
                var existing = await _store.GetConnectionStringAsync(_csBuilder, ct);
                if (!string.IsNullOrWhiteSpace(existing))
                    return existing;
            }
        }

        return _csBuilder.Build(request);
    }

    public async Task<ApplicationSettingsDto> GetApplicationSettingsAsync(CancellationToken ct = default)
    {
        var interval = int.TryParse(await _store.LoadSettingAsync(KeyInterval, ct), out var i) ? i : 60;
        var autoStart = (await _store.LoadSettingAsync(KeyAutoStart, ct)) == "true";
        var retention = int.TryParse(await _store.LoadSettingAsync(KeyRetention, ct), out var r) ? r : 365;
        var backup = await _store.LoadSettingAsync(KeyBackupLocation, ct);
        var db = await _store.LoadDatabaseSettingsAsync(ct);
        if (db is null)
        {
            db = new DatabaseSettingsDto(
                ".\\SQLEXPRESS", "PlantLogger", AuthenticationMode.WindowsIntegrated, null, false, false, null);
        }
        else
        {
            var connectionString = await _store.GetConnectionStringAsync(_csBuilder, ct);
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                var test = await _tester.TestAsync(connectionString, ct);
                db = db with { IsConnected = test.Success, LastError = test.Success ? null : test.Message };
            }
        }
        var plc = await _plcRepo.GetActiveAsync(ct);

        return new ApplicationSettingsDto(
            new LoggingSettingsDto(interval, autoStart, _logging.State, _logging.LastSuccessfulCollectionUtc,
                _logging.ConsecutiveFailureCount, retention, backup),
            plc?.IsSimulationMode ?? false,
            db);
    }

    public async Task SaveLoggingSettingsAsync(int intervalSeconds, bool autoStart, int retentionDays, string? backupLocation, CancellationToken ct = default)
    {
        if (intervalSeconds is < 5 or > 3600)
            throw new InvalidOperationException("Logging interval must be between 5 and 3600 seconds.");
        if (retentionDays is < 1 or > 3650)
            throw new InvalidOperationException("Retention days must be between 1 and 3650.");

        await _store.SaveSettingAsync(KeyInterval, intervalSeconds.ToString(), ct);
        await _store.SaveSettingAsync(KeyAutoStart, autoStart ? "true" : "false", ct);
        await _store.SaveSettingAsync(KeyRetention, retentionDays.ToString(), ct);
        if (backupLocation is not null)
            await _store.SaveSettingAsync(KeyBackupLocation, backupLocation, ct);
    }

    public Task<LogQueryResultDto> GetLogsAsync(LogQueryRequest request, CancellationToken ct = default) =>
        _logs.QueryAsync(request, ct);

    public Task BackupAsync(string path, CancellationToken ct = default) => _backup.BackupAsync(path, ct);
    public Task RestoreAsync(string path, CancellationToken ct = default) => _backup.RestoreAsync(path, ct);
}
