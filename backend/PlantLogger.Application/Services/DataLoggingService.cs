using Microsoft.Extensions.Logging;
using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;
using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Application.Services;

public sealed class DataLoggingService : IDataLoggingService, IAsyncDisposable
{
    private readonly IPlcConfigurationRepository _plcRepo;
    private readonly IRegisterMappingRepository _mappingRepo;
    private readonly IProcessReadingRepository _readings;
    private readonly IPendingReadingRepository _pending;
    private readonly IModbusConnectionService _modbus;
    private readonly ISecureConfigurationStore _store;
    private readonly IDatabaseConnectionTester _databaseTester;
    private readonly IConnectionStringBuilder _connectionStringBuilder;
    private readonly IDatabaseMigrationService _migrations;
    private readonly IApplicationLogRepository _appLogs;
    private readonly IEventPublisher _events;
    private readonly ILogger<DataLoggingService> _logger;

    private readonly object _gate = new();
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private LiveDataDto _latest = new(Array.Empty<MetricValueDto>(), ConnectionState.Disconnected, false, DateTime.UtcNow);

    public LoggerState State { get; private set; } = LoggerState.Stopped;
    public DateTime? LastSuccessfulCollectionUtc { get; private set; }
    public int ConsecutiveFailureCount { get; private set; }

    public event EventHandler<LiveDataDto>? LiveDataUpdated;
    public event EventHandler<LoggerState>? StateChanged;

    public DataLoggingService(
        IPlcConfigurationRepository plcRepo,
        IRegisterMappingRepository mappingRepo,
        IProcessReadingRepository readings,
        IPendingReadingRepository pending,
        IModbusConnectionService modbus,
        ISecureConfigurationStore store,
        IDatabaseConnectionTester databaseTester,
        IConnectionStringBuilder connectionStringBuilder,
        IDatabaseMigrationService migrations,
        IApplicationLogRepository appLogs,
        IEventPublisher events,
        ILogger<DataLoggingService> logger)
    {
        _plcRepo = plcRepo;
        _mappingRepo = mappingRepo;
        _readings = readings;
        _pending = pending;
        _modbus = modbus;
        _store = store;
        _databaseTester = databaseTester;
        _connectionStringBuilder = connectionStringBuilder;
        _migrations = migrations;
        _appLogs = appLogs;
        _events = events;
        _logger = logger;
    }

    public Task<LiveDataDto> GetLiveDataAsync(CancellationToken ct = default) =>
        Task.FromResult(_latest);

    public async Task StartAsync(CancellationToken ct = default)
    {
        var connectionString = await _store.GetConnectionStringAsync(_connectionStringBuilder, ct);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Configure a database before starting data logging.");

        var connectionTest = await _databaseTester.TestAsync(connectionString, ct);
        if (!connectionTest.Success)
            throw new InvalidOperationException($"Data logging cannot start: {connectionTest.Message}");

        var pendingMigrations = await _migrations.GetPendingMigrationsAsync(connectionString, ct);
        if (pendingMigrations.Count > 0)
            throw new InvalidOperationException("Data logging cannot start until database migrations are applied.");

        lock (_gate)
        {
            if (State is LoggerState.Running or LoggerState.Starting)
                return;
            SetState(LoggerState.Starting);
            _cts = new CancellationTokenSource();
            _loop = RunLoopAsync(_cts.Token);
        }

        await _appLogs.AddAsync(new ApplicationLog
        {
            Category = LogCategory.DataCollection,
            EventType = "LoggerStarted",
            Level = "Information",
            Message = "Data logging started."
        }, ct);

        SetState(LoggerState.Running);
        _events.Publish("LOGGER_STATUS_CHANGED", new { state = State.ToString() });
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        CancellationTokenSource? cts;
        Task? loop;
        lock (_gate)
        {
            if (State is LoggerState.Stopped or LoggerState.Stopping)
                return;
            SetState(LoggerState.Stopping);
            cts = _cts;
            loop = _loop;
            _cts = null;
            _loop = null;
        }

        if (cts is not null)
        {
            await cts.CancelAsync();
            if (loop is not null)
            {
                try { await loop; }
                catch (OperationCanceledException) { }
            }
            cts.Dispose();
        }

        SetState(LoggerState.Stopped);
        await _appLogs.AddAsync(new ApplicationLog
        {
            Category = LogCategory.DataCollection,
            EventType = "LoggerStopped",
            Level = "Information",
            Message = "Data logging stopped."
        }, ct);
        _events.Publish("LOGGER_STATUS_CHANGED", new { state = State.ToString() });
    }

    public async Task RefreshOnceAsync(CancellationToken ct = default)
    {
        await CollectOnceAsync(ct);
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var intervalSec = 60;
            try
            {
                var raw = await _store.LoadSettingAsync(SettingsService.KeyInterval, ct);
                if (int.TryParse(raw, out var parsed) && parsed >= 5)
                    intervalSec = parsed;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch { /* use default */ }

            try
            {
                await CollectOnceAsync(ct);
                await FlushPendingAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                ConsecutiveFailureCount++;
                _logger.LogError(ex, "Logging cycle failed");
                await SafeLogAsync(LogCategory.DataCollection, "CycleFailed", "Error", ex.Message, ex.ToString());
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(intervalSec), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task CollectOnceAsync(CancellationToken ct)
    {
        var plc = await _plcRepo.GetActiveAsync(ct);
        if (plc is null)
        {
            _latest = new LiveDataDto(Array.Empty<MetricValueDto>(), ConnectionState.Disconnected, false, DateTime.UtcNow);
            LiveDataUpdated?.Invoke(this, _latest);
            _events.Publish("LIVE_DATA_UPDATED", _latest);
            return;
        }

        var mappings = await _mappingRepo.GetByPlcAsync(plc.Id, enabledOnly: true, ct);
        if (!plc.IsSimulationMode)
            mappings = mappings.Where(mapping => mapping.HardwareVerified).ToArray();
        if (mappings.Count == 0)
        {
            var emptyMetrics = Array.Empty<MetricValueDto>();
            _latest = new LiveDataDto(emptyMetrics, _modbus.State, plc.IsSimulationMode, DateTime.UtcNow);
            LiveDataUpdated?.Invoke(this, _latest);
            _events.Publish("LIVE_DATA_UPDATED", _latest);
            return;
        }

        var batchId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var decoded = await _modbus.ReadEnabledMappingsAsync(plc, mappings, ct);

        var readings = new List<ProcessReading>();
        var metrics = new List<MetricValueDto>();

        foreach (var (mapping, value) in decoded)
        {
            var quality = value.Quality;
            if (plc.IsSimulationMode && quality == ReadingQuality.Good)
                quality = ReadingQuality.Simulated;

            readings.Add(new ProcessReading
            {
                PlcId = plc.Id,
                ParameterId = mapping.ParameterId,
                RecordTimeUtc = now,
                NumericValue = value.EngineeringValue,
                Quality = quality,
                CollectionBatchId = batchId,
                DataSource = plc.IsSimulationMode ? "SIMULATION" : "PLC",
                ErrorMessage = value.ErrorMessage
            });

            metrics.Add(new MetricValueDto(
                mapping.ParameterId,
                mapping.Parameter?.Name ?? "",
                mapping.Parameter?.DisplayName ?? "",
                mapping.Parameter?.Unit ?? "",
                value.EngineeringValue,
                quality,
                quality is ReadingQuality.Good or ReadingQuality.Simulated ? now : _latest.Metrics.FirstOrDefault(m => m.ParameterId == mapping.ParameterId)?.LastUpdateUtc,
                plc.IsSimulationMode ? "SIMULATION" : "PLC",
                null));
        }

        try
        {
            await _readings.InsertBatchAsync(readings, ct);
            LastSuccessfulCollectionUtc = now;
            ConsecutiveFailureCount = 0;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist readings; enqueueing pending records");
            ConsecutiveFailureCount++;
            var pending = readings.Select(r => new PendingReading
            {
                PlcId = r.PlcId,
                ParameterId = r.ParameterId,
                RecordTimeUtc = r.RecordTimeUtc,
                NumericValue = r.NumericValue,
                Quality = r.Quality,
                CollectionBatchId = r.CollectionBatchId,
                DataSource = r.DataSource,
                ErrorMessage = r.ErrorMessage
            });
            await _pending.EnqueueAsync(pending, ct);
            await SafeLogAsync(LogCategory.Database, "PersistFailed", "Warning", ex.Message, ex.ToString());
        }

        _latest = new LiveDataDto(metrics, _modbus.State, plc.IsSimulationMode, now);
        LiveDataUpdated?.Invoke(this, _latest);
        _events.Publish("LIVE_DATA_UPDATED", _latest);
    }

    private async Task FlushPendingAsync(CancellationToken ct)
    {
        var batch = await _pending.DequeueBatchAsync(100, ct);
        if (batch.Count == 0) return;

        try
        {
            var readings = batch.Select(p => new ProcessReading
            {
                PlcId = p.PlcId,
                ParameterId = p.ParameterId,
                RecordTimeUtc = p.RecordTimeUtc,
                NumericValue = p.NumericValue,
                Quality = p.Quality,
                CollectionBatchId = p.CollectionBatchId,
                DataSource = p.DataSource,
                ErrorMessage = p.ErrorMessage
            }).ToList();

            await _readings.InsertBatchAsync(readings, ct);
            await _pending.DeleteAsync(batch.Select(b => b.Id), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            await _pending.IncrementRetryAsync(batch.Select(b => b.Id), ct);
            _logger.LogWarning(ex, "Pending reading flush failed");
        }
    }

    private void SetState(LoggerState state)
    {
        State = state;
        StateChanged?.Invoke(this, state);
    }

    private async Task SafeLogAsync(LogCategory category, string eventType, string level, string message, string? details)
    {
        try
        {
            await _appLogs.AddAsync(new ApplicationLog
            {
                Category = category,
                EventType = eventType,
                Level = level,
                Message = message,
                ExceptionDetails = details
            });
        }
        catch { /* swallow */ }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }
}
