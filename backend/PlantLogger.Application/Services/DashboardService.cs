using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Application.Services;

public sealed class DashboardService
{
    private readonly IPlcConfigurationRepository _plcRepo;
    private readonly IProcessReadingRepository _readings;
    private readonly IApplicationLogRepository _logs;
    private readonly IDataLoggingService _loggerService;
    private readonly IModbusConnectionService _modbus;
    private readonly ISecureConfigurationStore _configStore;
    private readonly IDatabaseConnectionTester _dbTester;
    private readonly IConnectionStringBuilder _csBuilder;

    public DashboardService(
        IPlcConfigurationRepository plcRepo,
        IProcessReadingRepository readings,
        IApplicationLogRepository logs,
        IDataLoggingService loggerService,
        IModbusConnectionService modbus,
        ISecureConfigurationStore configStore,
        IDatabaseConnectionTester dbTester,
        IConnectionStringBuilder csBuilder)
    {
        _plcRepo = plcRepo;
        _readings = readings;
        _logs = logs;
        _loggerService = loggerService;
        _modbus = modbus;
        _configStore = configStore;
        _dbTester = dbTester;
        _csBuilder = csBuilder;
    }

    public async Task<SystemStatusDto> GetSystemStatusAsync(CancellationToken ct = default)
    {
        var plc = await _plcRepo.GetActiveAsync(ct);
        var dbSettings = await _configStore.LoadDatabaseSettingsAsync(ct);
        var dbConnected = false;
        string? dbError = null;

        if (dbSettings is not null)
        {
            var cs = await _configStore.LoadSettingAsync("ConnectionString", ct);
            if (!string.IsNullOrEmpty(cs))
            {
                var test = await _dbTester.TestAsync(cs, ct);
                dbConnected = test.Success;
                dbError = test.Success ? null : test.Message;
            }
        }

        var setupComplete = await _configStore.LoadSettingAsync("SetupComplete", ct) == "true";

        return new SystemStatusDto(
            _modbus.State,
            dbConnected,
            _loggerService.State,
            _loggerService.LastSuccessfulCollectionUtc,
            plc?.IsSimulationMode ?? false,
            setupComplete,
            typeof(DashboardService).Assembly.GetName().Version?.ToString() ?? "1.0.0",
            plc?.Name,
            dbError);
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken ct = default)
    {
        var system = await GetSystemStatusAsync(ct);
        var live = await _loggerService.GetLiveDataAsync(ct);
        var plc = await _plcRepo.GetActiveAsync(ct);

        IReadOnlyList<TrendPointDto> trend = Array.Empty<TrendPointDto>();
        if (plc is not null && live.Metrics.Count > 0)
        {
            var first = live.Metrics[0];
            var from = DateTime.UtcNow.AddHours(-1);
            var readings = await _readings.GetTrendAsync(plc.Id, first.ParameterId, from, DateTime.UtcNow, ct);
            trend = readings.Select(r => new TrendPointDto(r.RecordTimeUtc, r.ParameterId, r.NumericValue, r.Quality)).ToList();
        }

        var recent = await _logs.GetRecentAsync(20, ct);
        var activity = recent.Select(l => new ActivityItemDto(l.TimestampUtc, l.Level, l.Category.ToString(), l.EventType, l.Message)).ToList();

        return new DashboardSummaryDto(system, live.Metrics, trend, activity);
    }

    public async Task<IReadOnlyList<TrendPointDto>> GetTrendAsync(Guid parameterId, DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
    {
        var plc = await _plcRepo.GetActiveAsync(ct);
        if (plc is null) return Array.Empty<TrendPointDto>();
        var readings = await _readings.GetTrendAsync(plc.Id, parameterId, fromUtc, toUtc, ct);
        return readings.Select(r => new TrendPointDto(r.RecordTimeUtc, r.ParameterId, r.NumericValue, r.Quality)).ToList();
    }
}
