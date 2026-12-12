using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;

namespace PlantLogger.Application.Services;

public sealed class HistoricalDataService
{
    private readonly IProcessReadingRepository _readings;
    private readonly IExportService _export;
    private readonly IEventPublisher _events;

    public HistoricalDataService(IProcessReadingRepository readings, IExportService export, IEventPublisher events)
    {
        _readings = readings;
        _export = export;
        _events = events;
    }

    public Task<HistoricalQueryResultDto> QueryAsync(HistoricalQueryRequest request, CancellationToken ct = default)
    {
        if (request.FromUtc >= request.ToUtc)
            throw new InvalidOperationException("From date/time must be earlier than To date/time.");
        if (request.Page < 1) throw new InvalidOperationException("Page must be >= 1.");
        if (request.PageSize is < 1 or > 500) throw new InvalidOperationException("Page size must be between 1 and 500.");

        return _readings.QueryHistoricalAsync(request, ct);
    }

    public async Task<byte[]> ExportExcelAsync(ExportRequest request, CancellationToken ct = default)
    {
        var bytes = await _export.ExportExcelAsync(request.FromUtc, request.ToUtc, request.PlcId, request.ParameterIds, ct);
        _events.Publish("APPLICATION_NOTIFICATION", new { type = "success", message = "Excel export generated." });
        return bytes;
    }

    public async Task<byte[]> ExportCsvAsync(ExportRequest request, CancellationToken ct = default)
    {
        var bytes = await _export.ExportCsvAsync(request.FromUtc, request.ToUtc, request.PlcId, request.ParameterIds, ct);
        _events.Publish("APPLICATION_NOTIFICATION", new { type = "success", message = "CSV export generated." });
        return bytes;
    }
}
