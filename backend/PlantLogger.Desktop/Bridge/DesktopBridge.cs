using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.WinForms;
using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;
using PlantLogger.Application.Services;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Desktop.Bridge;

/// <summary>
/// Secure allowlisted messaging bridge between WebView2 and application services.
/// </summary>
public sealed class DesktopBridge
{
    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "GET_SYSTEM_STATUS", "GET_LIVE_DATA", "GET_DASHBOARD_SUMMARY", "GET_TREND_DATA",
        "GET_REGISTER_MAPPINGS", "SAVE_REGISTER_MAPPING", "DELETE_REGISTER_MAPPING",
        "SET_REGISTER_ENABLED", "TEST_REGISTER_READ",
        "GET_PLC_CONFIGURATION", "SAVE_PLC_CONFIGURATION", "TEST_PLC_CONNECTION",
        "CONNECT_PLC", "DISCONNECT_PLC",
        "START_LOGGING", "STOP_LOGGING", "REFRESH_LIVE_DATA",
        "GET_HISTORICAL_DATA", "EXPORT_EXCEL", "EXPORT_CSV",
        "TEST_DATABASE_CONNECTION", "GET_DATABASE_SETTINGS", "SAVE_DATABASE_SETTINGS",
        "GET_APPLICATION_SETTINGS", "SAVE_APPLICATION_SETTINGS", "GET_APPLICATION_LOGS",
        "SET_SIMULATION_MODE", "BACKUP_DATABASE", "RESTORE_DATABASE",
        "GET_SETUP_STATUS", "COMPLETE_SETUP"
    };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEventPublisher _events;
    private readonly IDataLoggingService _logging;
    private readonly ILogger<DesktopBridge> _logger;
    private readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private WebView2? _webView;

    public DesktopBridge(
        IServiceScopeFactory scopeFactory,
        IEventPublisher events,
        IDataLoggingService logging,
        ILogger<DesktopBridge> logger)
    {
        _scopeFactory = scopeFactory;
        _events = events;
        _logging = logging;
        _logger = logger;
    }

    public void Attach(WebView2 webView)
    {
        _webView = webView;
        webView.CoreWebView2.WebMessageReceived += async (_, args) =>
        {
            try
            {
                await HandleMessageAsync(args.TryGetWebMessageAsString());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Bridge message handling failed");
            }
        };

        _events.EventPublished += (_, evt) => PostEvent(evt);
        _logging.LiveDataUpdated += (_, data) =>
            PostEvent(new BridgeEvent("LIVE_DATA_UPDATED", data, DateTime.UtcNow));
    }

    private async Task HandleMessageAsync(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || _webView is null) return;

        BridgeRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<BridgeRequest>(raw, _json);
        }
        catch
        {
            return;
        }

        if (request is null || string.IsNullOrWhiteSpace(request.RequestId))
            return;

        if (!Allowed.Contains(request.Operation))
        {
            await PostResponseAsync(new BridgeResponse(request.RequestId, false, null, "FORBIDDEN",
                $"Operation '{request.Operation}' is not allowed."));
            return;
        }

        try
        {
            var data = await DispatchAsync(request.Operation, request.Payload);
            await PostResponseAsync(new BridgeResponse(request.RequestId, true, data, null, null));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Operation {Op} failed", request.Operation);
            await PostResponseAsync(new BridgeResponse(request.RequestId, false, null, "ERROR", ex.Message));
        }
    }

    private async Task<object?> DispatchAsync(string operation, object? payload)
    {
        using var scope = _scopeFactory.CreateScope();
        var sp = scope.ServiceProvider;
        JsonElement node = payload switch
        {
            JsonElement el => el,
            null => default,
            _ => JsonSerializer.SerializeToElement(payload, _json)
        };

        switch (operation.ToUpperInvariant())
        {
            case "GET_SYSTEM_STATUS":
                return await sp.GetRequiredService<DashboardService>().GetSystemStatusAsync();
            case "GET_DASHBOARD_SUMMARY":
                return await sp.GetRequiredService<DashboardService>().GetDashboardSummaryAsync();
            case "GET_LIVE_DATA":
                return await sp.GetRequiredService<IDataLoggingService>().GetLiveDataAsync();
            case "REFRESH_LIVE_DATA":
                await sp.GetRequiredService<IDataLoggingService>().RefreshOnceAsync();
                return await sp.GetRequiredService<IDataLoggingService>().GetLiveDataAsync();
            case "GET_TREND_DATA":
            {
                var p = Deserialize<TrendRequest>(node);
                return await sp.GetRequiredService<DashboardService>().GetTrendAsync(p.ParameterId, p.FromUtc, p.ToUtc);
            }
            case "GET_PLC_CONFIGURATION":
                return await sp.GetRequiredService<PlcConfigurationService>().GetActiveAsync();
            case "SAVE_PLC_CONFIGURATION":
                return await sp.GetRequiredService<PlcConfigurationService>().SaveAsync(Deserialize<SavePlcConfigurationRequest>(node));
            case "TEST_PLC_CONNECTION":
                return await sp.GetRequiredService<PlcConfigurationService>().TestConnectionAsync();
            case "CONNECT_PLC":
                await sp.GetRequiredService<PlcConfigurationService>().ConnectAsync();
                return new { ok = true };
            case "DISCONNECT_PLC":
                await sp.GetRequiredService<PlcConfigurationService>().DisconnectAsync();
                return new { ok = true };
            case "GET_REGISTER_MAPPINGS":
            {
                MappingQuery p = new(null, false, null);
                if (node.ValueKind is JsonValueKind.Object)
                {
                    p = new(
                        node.TryGetProperty("plcId", out var plc) && plc.ValueKind != JsonValueKind.Null ? plc.GetGuid() : null,
                        node.TryGetProperty("enabledOnly", out var en) && en.GetBoolean(),
                        node.TryGetProperty("search", out var s) ? s.GetString() : null);
                }
                return await sp.GetRequiredService<RegisterMappingService>().GetAllAsync(p.PlcId, p.EnabledOnly, p.Search);
            }
            case "SAVE_REGISTER_MAPPING":
                return await sp.GetRequiredService<RegisterMappingService>().SaveAsync(Deserialize<SaveRegisterMappingRequest>(node));
            case "DELETE_REGISTER_MAPPING":
            {
                var id = node.GetProperty("id").GetGuid();
                await sp.GetRequiredService<RegisterMappingService>().DeleteAsync(id);
                return new { ok = true };
            }
            case "SET_REGISTER_ENABLED":
            {
                var id = node.GetProperty("id").GetGuid();
                var enabled = node.GetProperty("enabled").GetBoolean();
                await sp.GetRequiredService<RegisterMappingService>().SetEnabledAsync(id, enabled);
                return new { ok = true };
            }
            case "TEST_REGISTER_READ":
            {
                var id = node.GetProperty("id").GetGuid();
                return await sp.GetRequiredService<RegisterMappingService>().TestReadAsync(id);
            }
            case "START_LOGGING":
                await sp.GetRequiredService<IDataLoggingService>().StartAsync();
                return new { state = "Running" };
            case "STOP_LOGGING":
                await sp.GetRequiredService<IDataLoggingService>().StopAsync();
                return new { state = "Stopped" };
            case "GET_HISTORICAL_DATA":
                return await sp.GetRequiredService<HistoricalDataService>().QueryAsync(Deserialize<HistoricalQueryRequest>(node));
            case "EXPORT_EXCEL":
                return await ExportAsync(sp, Deserialize<ExportRequest>(node), excel: true);
            case "EXPORT_CSV":
                return await ExportAsync(sp, Deserialize<ExportRequest>(node), excel: false);
            case "GET_DATABASE_SETTINGS":
                return await sp.GetRequiredService<SettingsService>().GetDatabaseSettingsAsync();
            case "TEST_DATABASE_CONNECTION":
                return node.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
                    ? await sp.GetRequiredService<SettingsService>().TestConfiguredDatabaseAsync()
                    : await sp.GetRequiredService<SettingsService>().TestDatabaseAsync(Deserialize<SaveDatabaseSettingsRequest>(node));
            case "SAVE_DATABASE_SETTINGS":
            {
                var req = Deserialize<SaveDatabaseSettingsRequest>(node);
                var migrate = node.TryGetProperty("migrate", out var m) && m.GetBoolean();
                await sp.GetRequiredService<SettingsService>().SaveDatabaseSettingsAsync(req, migrate);
                return new { ok = true };
            }
            case "GET_APPLICATION_SETTINGS":
                return await sp.GetRequiredService<SettingsService>().GetApplicationSettingsAsync();
            case "SAVE_APPLICATION_SETTINGS":
            {
                var interval = node.GetProperty("intervalSeconds").GetInt32();
                var autoStart = node.GetProperty("autoStartLogging").GetBoolean();
                var retention = node.GetProperty("retentionDays").GetInt32();
                string? backup = node.TryGetProperty("backupLocation", out var b) ? b.GetString() : null;
                await sp.GetRequiredService<SettingsService>().SaveLoggingSettingsAsync(interval, autoStart, retention, backup);
                return new { ok = true };
            }
            case "GET_APPLICATION_LOGS":
                return await sp.GetRequiredService<SettingsService>().GetLogsAsync(Deserialize<LogQueryRequest>(node));
            case "SET_SIMULATION_MODE":
            {
                var enabled = node.GetProperty("enabled").GetBoolean();
                var plcSvc = sp.GetRequiredService<PlcConfigurationService>();
                var current = await plcSvc.GetActiveAsync()
                    ?? throw new InvalidOperationException("Configure PLC first.");
                await plcSvc.SaveAsync(new SavePlcConfigurationRequest(
                    current.Id, current.Name, current.Manufacturer, current.Model,
                    current.IpAddress, current.Port, current.UnitId,
                    current.ConnectionTimeoutMs, current.RequestTimeoutMs, current.ReconnectionIntervalMs,
                    enabled));
                return new { enabled };
            }
            case "BACKUP_DATABASE":
            {
                var path = PromptSaveFile("Backup files (*.bak)|*.bak", "PlantLogger-backup.bak");
                if (path is null) return new ExportResultDto(false, null, "Cancelled.");
                await sp.GetRequiredService<SettingsService>().BackupAsync(path);
                return new ExportResultDto(true, path, "Backup completed.");
            }
            case "RESTORE_DATABASE":
            {
                var path = PromptOpenFile("Backup files (*.bak)|*.bak");
                if (path is null) return new ExportResultDto(false, null, "Cancelled.");
                await sp.GetRequiredService<SettingsService>().RestoreAsync(path);
                return new ExportResultDto(true, path, "Restore completed.");
            }
            case "GET_SETUP_STATUS":
                return await sp.GetRequiredService<SettingsService>().GetSetupStatusAsync();
            case "COMPLETE_SETUP":
                await sp.GetRequiredService<SettingsService>().CompleteSetupAsync();
                return new { ok = true };
            default:
                throw new InvalidOperationException("Unhandled operation.");
        }
    }

    private async Task<ExportResultDto> ExportAsync(IServiceProvider sp, ExportRequest request, bool excel)
    {
        var filter = excel ? "Excel Workbook (*.xlsx)|*.xlsx" : "CSV (*.csv)|*.csv";
        var name = excel ? "PlantLogger-export.xlsx" : "PlantLogger-export.csv";
        var path = PromptSaveFile(filter, name);
        if (path is null) return new ExportResultDto(false, null, "Export cancelled.");

        var hist = sp.GetRequiredService<HistoricalDataService>();
        var bytes = excel
            ? await hist.ExportExcelAsync(request)
            : await hist.ExportCsvAsync(request);
        await File.WriteAllBytesAsync(path, bytes);
        return new ExportResultDto(true, path, "Export saved.");
    }

    private static string? PromptSaveFile(string filter, string fileName)
    {
        using var dialog = new SaveFileDialog { Filter = filter, FileName = fileName, AddExtension = true };
        return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
    }

    private static string? PromptOpenFile(string filter)
    {
        using var dialog = new OpenFileDialog { Filter = filter };
        return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
    }

    private T Deserialize<T>(JsonElement node) =>
        JsonSerializer.Deserialize<T>(node.GetRawText(), _json)
        ?? throw new InvalidOperationException($"Invalid payload for {typeof(T).Name}.");

    private Task PostResponseAsync(BridgeResponse response)
    {
        if (_webView?.CoreWebView2 is null) return Task.CompletedTask;
        var json = JsonSerializer.Serialize(response, _json);
        if (_webView.InvokeRequired)
        {
            _webView.BeginInvoke(() => _webView.CoreWebView2?.PostWebMessageAsString(json));
        }
        else
        {
            _webView.CoreWebView2.PostWebMessageAsString(json);
        }
        return Task.CompletedTask;
    }

    private void PostEvent(BridgeEvent evt)
    {
        if (_webView?.CoreWebView2 is null) return;
        var envelope = new { type = "event", evt.EventType, evt.Payload, evt.TimestampUtc };
        var json = JsonSerializer.Serialize(envelope, _json);
        try
        {
            _webView.BeginInvoke(() => _webView.CoreWebView2?.PostWebMessageAsString(json));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed posting event");
        }
    }

    private sealed record TrendRequest(Guid ParameterId, DateTime FromUtc, DateTime ToUtc);
    private sealed record MappingQuery(Guid? PlcId, bool EnabledOnly, string? Search);
}
