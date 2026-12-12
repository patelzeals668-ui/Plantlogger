using PlantLogger.Application.DTOs;
using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Application.Interfaces;

public interface IPlcConfigurationRepository
{
    Task<PlcConfiguration?> GetActiveAsync(CancellationToken ct = default);
    Task<PlcConfiguration?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<PlcConfiguration> UpsertAsync(PlcConfiguration entity, CancellationToken ct = default);
}

public interface IRegisterMappingRepository
{
    Task<IReadOnlyList<PlcRegisterMapping>> GetByPlcAsync(Guid plcId, bool enabledOnly = false, CancellationToken ct = default);
    Task<PlcRegisterMapping?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<PlcRegisterMapping> UpsertAsync(PlcRegisterMapping mapping, PlcParameter parameter, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task SetEnabledAsync(Guid id, bool enabled, CancellationToken ct = default);
    Task MarkVerifiedAsync(Guid id, CancellationToken ct = default);
}

public interface IProcessReadingRepository
{
    Task InsertBatchAsync(IEnumerable<ProcessReading> readings, CancellationToken ct = default);
    Task<IReadOnlyList<ProcessReading>> GetLatestPerParameterAsync(Guid plcId, CancellationToken ct = default);
    Task<IReadOnlyList<ProcessReading>> GetTrendAsync(Guid plcId, Guid parameterId, DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
    Task<HistoricalQueryResultDto> QueryHistoricalAsync(HistoricalQueryRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ProcessReading>> GetForExportAsync(DateTime fromUtc, DateTime toUtc, Guid? plcId, IReadOnlyList<Guid>? parameterIds, CancellationToken ct = default);
}

public interface IPendingReadingRepository
{
    Task EnqueueAsync(IEnumerable<PendingReading> readings, CancellationToken ct = default);
    Task<IReadOnlyList<PendingReading>> DequeueBatchAsync(int maxCount, CancellationToken ct = default);
    Task DeleteAsync(IEnumerable<long> ids, CancellationToken ct = default);
    Task IncrementRetryAsync(IEnumerable<long> ids, CancellationToken ct = default);
}

public interface IApplicationLogRepository
{
    Task AddAsync(ApplicationLog log, CancellationToken ct = default);
    Task<LogQueryResultDto> QueryAsync(LogQueryRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ApplicationLog>> GetRecentAsync(int count, CancellationToken ct = default);
}

public interface ISettingsRepository
{
    Task<string?> GetAsync(string key, CancellationToken ct = default);
    Task SetAsync(string key, string value, string? description = null, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct = default);
}

public interface IDatabaseMigrationService
{
    Task EnsureCreatedAndMigratedAsync(string connectionString, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetPendingMigrationsAsync(string connectionString, CancellationToken ct = default);
    Task SeedAsync(CancellationToken ct = default);
}

public interface IDatabaseConnectionTester
{
    Task<ConnectionTestResultDto> TestAsync(string connectionString, CancellationToken ct = default);
}

public interface IConnectionStringBuilder
{
    string Build(SaveDatabaseSettingsRequest settings);
    string BuildMasked(SaveDatabaseSettingsRequest settings);
}

public interface ISecureConfigurationStore
{
    Task SaveDatabaseSettingsAsync(SaveDatabaseSettingsRequest settings, CancellationToken ct = default);
    Task<DatabaseSettingsDto?> LoadDatabaseSettingsAsync(CancellationToken ct = default);
    Task<bool> HasDatabaseSettingsAsync(CancellationToken ct = default);
    Task<string?> GetConnectionStringAsync(IConnectionStringBuilder builder, CancellationToken ct = default);
    Task SaveSettingAsync(string key, string value, CancellationToken ct = default);
    Task<string?> LoadSettingAsync(string key, CancellationToken ct = default);
}

public interface IExportService
{
    Task<byte[]> ExportExcelAsync(DateTime fromUtc, DateTime toUtc, Guid? plcId, IReadOnlyList<Guid>? parameterIds, CancellationToken ct = default);
    Task<byte[]> ExportCsvAsync(DateTime fromUtc, DateTime toUtc, Guid? plcId, IReadOnlyList<Guid>? parameterIds, CancellationToken ct = default);
}

public interface IModbusConnectionService
{
    ConnectionState State { get; }
    DateTime? LastSuccessfulCommunicationUtc { get; }
    event EventHandler<ConnectionState>? StateChanged;
    Task ConnectAsync(PlcConfiguration config, CancellationToken ct = default);
    Task DisconnectAsync(CancellationToken ct = default);
    Task<ConnectionTestResultDto> TestConnectionAsync(PlcConfiguration config, CancellationToken ct = default);
    Task<RegisterTestResultDto> TestRegisterAsync(PlcConfiguration config, PlcRegisterMapping mapping, CancellationToken ct = default);
    Task<IReadOnlyList<(PlcRegisterMapping Mapping, Domain.ValueObjects.DecodedValue Value)>> ReadEnabledMappingsAsync(
        PlcConfiguration config,
        IReadOnlyList<PlcRegisterMapping> mappings,
        CancellationToken ct = default);
}

public interface IDataLoggingService
{
    LoggerState State { get; }
    DateTime? LastSuccessfulCollectionUtc { get; }
    int ConsecutiveFailureCount { get; }
    event EventHandler<LiveDataDto>? LiveDataUpdated;
    event EventHandler<LoggerState>? StateChanged;
    Task StartAsync(CancellationToken ct = default);
    Task StopAsync(CancellationToken ct = default);
    Task<LiveDataDto> GetLiveDataAsync(CancellationToken ct = default);
    Task RefreshOnceAsync(CancellationToken ct = default);
}

public interface IEventPublisher
{
    event EventHandler<BridgeEvent>? EventPublished;
    void Publish(string eventType, object? payload);
}

public interface IBackupService
{
    Task BackupAsync(string destinationPath, CancellationToken ct = default);
    Task RestoreAsync(string sourcePath, CancellationToken ct = default);
}
