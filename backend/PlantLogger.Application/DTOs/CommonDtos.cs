using PlantLogger.Domain.Enums;

namespace PlantLogger.Application.DTOs;

public sealed record BridgeRequest(
    string RequestId,
    string Operation,
    object? Payload);

public sealed record BridgeResponse(
    string RequestId,
    bool Success,
    object? Data,
    string? ErrorCode,
    string? ErrorMessage);

public sealed record BridgeEvent(
    string EventType,
    object? Payload,
    DateTime TimestampUtc);

public sealed record SystemStatusDto(
    ConnectionState PlcState,
    bool DatabaseConnected,
    LoggerState LoggerState,
    DateTime? LastSuccessfulCollectionUtc,
    bool IsSimulationMode,
    bool SetupComplete,
    string ApplicationVersion,
    string? PlcName,
    string? LastError);

public sealed record MetricValueDto(
    Guid ParameterId,
    string Name,
    string DisplayName,
    string Unit,
    decimal? Value,
    ReadingQuality Quality,
    DateTime? LastUpdateUtc,
    string DataSource,
    decimal? TrendDelta);

public sealed record LiveDataDto(
    IReadOnlyList<MetricValueDto> Metrics,
    ConnectionState PlcState,
    bool IsSimulationMode,
    DateTime TimestampUtc);

public sealed record DashboardSummaryDto(
    SystemStatusDto System,
    IReadOnlyList<MetricValueDto> Metrics,
    IReadOnlyList<TrendPointDto> Trend,
    IReadOnlyList<ActivityItemDto> RecentActivity);

public sealed record TrendPointDto(
    DateTime TimestampUtc,
    Guid ParameterId,
    decimal? Value,
    ReadingQuality Quality);

public sealed record ActivityItemDto(
    DateTime TimestampUtc,
    string Level,
    string Category,
    string EventType,
    string Message);

public sealed record PlcConfigurationDto(
    Guid Id,
    string Name,
    string Manufacturer,
    string Model,
    string IpAddress,
    int Port,
    byte UnitId,
    int ConnectionTimeoutMs,
    int RequestTimeoutMs,
    int ReconnectionIntervalMs,
    bool IsActive,
    bool IsSimulationMode,
    DateTime? LastSuccessfulCommunicationUtc);

public sealed record SavePlcConfigurationRequest(
    Guid? Id,
    string Name,
    string Manufacturer,
    string Model,
    string IpAddress,
    int Port,
    byte UnitId,
    int ConnectionTimeoutMs,
    int RequestTimeoutMs,
    int ReconnectionIntervalMs,
    bool IsSimulationMode);

public sealed record ConnectionTestResultDto(
    bool Success,
    string Message,
    int? LatencyMs,
    DateTime TimestampUtc);

public sealed record RegisterMappingDto(
    Guid Id,
    Guid PlcId,
    Guid ParameterId,
    string ParameterName,
    string DisplayName,
    string Unit,
    ModbusFunctionCode FunctionCode,
    int RegisterAddress,
    AddressConvention AddressConvention,
    RegisterDataType DataType,
    WordOrder WordOrder,
    ByteOrder ByteOrder,
    decimal ScalingFactor,
    decimal Offset,
    bool IsEnabled,
    bool HardwareVerified,
    string? Notes);

public sealed record SaveRegisterMappingRequest(
    Guid? Id,
    Guid PlcId,
    Guid? ParameterId,
    string ParameterName,
    string DisplayName,
    string Unit,
    ModbusFunctionCode FunctionCode,
    int RegisterAddress,
    AddressConvention AddressConvention,
    RegisterDataType DataType,
    WordOrder WordOrder,
    ByteOrder ByteOrder,
    decimal ScalingFactor,
    decimal Offset,
    bool IsEnabled,
    string? Notes);

public sealed record RegisterTestResultDto(
    bool Success,
    decimal? Value,
    string? Unit,
    ReadingQuality Quality,
    string Message,
    ushort[]? RawRegisters);

public sealed record HistoricalQueryRequest(
    DateTime FromUtc,
    DateTime ToUtc,
    Guid? PlcId,
    IReadOnlyList<Guid>? ParameterIds,
    ReadingQuality? Quality,
    int Page,
    int PageSize,
    string SortBy,
    bool SortDescending);

public sealed record HistoricalQueryResultDto(
    IReadOnlyList<HistoricalRowDto> Rows,
    int TotalRecords,
    int Page,
    int PageSize);

public sealed record HistoricalRowDto(
    DateTime TimestampUtc,
    Guid CollectionBatchId,
    IReadOnlyDictionary<string, decimal?> Values,
    IReadOnlyDictionary<string, ReadingQuality> Qualities);

public sealed record ExportRequest(
    DateTime FromUtc,
    DateTime ToUtc,
    Guid? PlcId,
    IReadOnlyList<Guid>? ParameterIds,
    string Format);

public sealed record ExportResultDto(
    bool Success,
    string? FilePath,
    string Message);

public sealed record DatabaseSettingsDto(
    string ServerInstance,
    string DatabaseName,
    AuthenticationMode AuthenticationMode,
    string? Username,
    bool HasPassword,
    bool IsConnected,
    string? LastError);

public sealed record SaveDatabaseSettingsRequest(
    string ServerInstance,
    string DatabaseName,
    AuthenticationMode AuthenticationMode,
    string? Username,
    string? Password);

public sealed record LoggingSettingsDto(
    int IntervalSeconds,
    bool AutoStartLogging,
    LoggerState State,
    DateTime? LastSuccessfulCollectionUtc,
    int ConsecutiveFailureCount,
    int RetentionDays,
    string? BackupLocation);

public sealed record ApplicationSettingsDto(
    LoggingSettingsDto Logging,
    bool IsSimulationMode,
    DatabaseSettingsDto Database);

public sealed record SetupStatusDto(
    bool DatabaseConfigured,
    bool DatabaseConnected,
    bool DatabaseMigrated,
    bool PlcConfigured,
    bool SetupComplete,
    string? DatabaseError);

public sealed record LogQueryRequest(
    DateTime? FromUtc,
    DateTime? ToUtc,
    string? Level,
    LogCategory? Category,
    int Page,
    int PageSize);

public sealed record LogQueryResultDto(
    IReadOnlyList<ActivityItemDto> Items,
    int TotalRecords);
