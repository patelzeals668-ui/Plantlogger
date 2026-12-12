using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using PlantLogger.Application.Interfaces;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Infrastructure.Export;

public sealed class ExportService : IExportService
{
    private readonly IProcessReadingRepository _readings;

    public ExportService(IProcessReadingRepository readings) => _readings = readings;

    public async Task<byte[]> ExportExcelAsync(DateTime fromUtc, DateTime toUtc, Guid? plcId, IReadOnlyList<Guid>? parameterIds, CancellationToken ct = default)
    {
        var data = await _readings.GetForExportAsync(fromUtc, toUtc, plcId, parameterIds, ct);
        var pivoted = Pivot(data);

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Process Readings");

        ws.Cell(1, 1).Value = "PlantLogger Historical Report";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(2, 1).Value = $"Generated (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}";
        ws.Cell(3, 1).Value = $"Range (UTC): {fromUtc:yyyy-MM-dd HH:mm:ss} → {toUtc:yyyy-MM-dd HH:mm:ss}";

        var headers = new List<string> { "Timestamp UTC", "Batch Id" };
        headers.AddRange(pivoted.ParameterNames.Select(n =>
        {
            var unit = pivoted.Units.GetValueOrDefault(n);
            return string.IsNullOrEmpty(unit) ? n : $"{n} ({unit})";
        }));
        headers.Add("Quality Summary");

        const int headerRow = 5;
        for (var c = 0; c < headers.Count; c++)
        {
            var cell = ws.Cell(headerRow, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#142338");
            cell.Style.Font.FontColor = XLColor.White;
        }

        var row = headerRow + 1;
        foreach (var item in pivoted.Rows)
        {
            ws.Cell(row, 1).Value = item.TimestampUtc;
            ws.Cell(row, 1).Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
            ws.Cell(row, 2).Value = item.BatchId.ToString();
            var col = 3;
            foreach (var name in pivoted.ParameterNames)
            {
                if (item.Values.TryGetValue(name, out var v) && v.HasValue)
                {
                    ws.Cell(row, col).Value = v.Value;
                    ws.Cell(row, col).Style.NumberFormat.Format = "0.000";
                }
                col++;
            }
            ws.Cell(row, col).Value = string.Join("; ", item.Qualities.Select(kv => $"{kv.Key}:{kv.Value}"));
            row++;
        }

        ws.SheetView.FreezeRows(headerRow);
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportCsvAsync(DateTime fromUtc, DateTime toUtc, Guid? plcId, IReadOnlyList<Guid>? parameterIds, CancellationToken ct = default)
    {
        var data = await _readings.GetForExportAsync(fromUtc, toUtc, plcId, parameterIds, ct);
        var pivoted = Pivot(data);

        using var ms = new MemoryStream();
        await using var writer = new StreamWriter(ms, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var header = new List<string> { "TimestampUtc", "BatchId" };
        foreach (var name in pivoted.ParameterNames)
        {
            var unit = pivoted.Units.GetValueOrDefault(name);
            header.Add(string.IsNullOrEmpty(unit) ? name : $"{name} ({unit})");
            header.Add($"{name}_Quality");
        }
        await writer.WriteLineAsync(string.Join(",", header.Select(EscapeCsv)));

        foreach (var item in pivoted.Rows)
        {
            var fields = new List<string>
            {
                item.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                item.BatchId.ToString()
            };
            foreach (var name in pivoted.ParameterNames)
            {
                fields.Add(item.Values.TryGetValue(name, out var v) && v.HasValue
                    ? v.Value.ToString(CultureInfo.InvariantCulture)
                    : "");
                fields.Add(item.Qualities.TryGetValue(name, out var q) ? q.ToString() : "");
            }
            await writer.WriteLineAsync(string.Join(",", fields.Select(EscapeCsv)));
        }

        await writer.FlushAsync(ct);
        return ms.ToArray();
    }

    private static string EscapeCsv(string? value)
    {
        value ??= "";
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private static PivotResult Pivot(IReadOnlyList<Domain.Entities.ProcessReading> data)
    {
        var names = data.Select(d => d.Parameter?.Name ?? d.ParameterId.ToString()).Distinct().OrderBy(n => n).ToList();
        var units = data
            .Where(d => d.Parameter is not null)
            .GroupBy(d => d.Parameter!.Name)
            .ToDictionary(g => g.Key, g => g.First().Parameter!.Unit);

        var rows = data.GroupBy(d => d.CollectionBatchId)
            .OrderBy(g => g.Min(x => x.RecordTimeUtc))
            .Select(g =>
            {
                var values = new Dictionary<string, decimal?>();
                var qualities = new Dictionary<string, ReadingQuality>();
                foreach (var r in g)
                {
                    var name = r.Parameter?.Name ?? r.ParameterId.ToString();
                    values[name] = r.NumericValue;
                    qualities[name] = r.Quality;
                }
                return new PivotRow(g.Min(x => x.RecordTimeUtc), g.Key, values, qualities);
            }).ToList();

        return new PivotResult(names, units, rows);
    }

    private sealed record PivotRow(DateTime TimestampUtc, Guid BatchId, Dictionary<string, decimal?> Values, Dictionary<string, ReadingQuality> Qualities);
    private sealed record PivotResult(List<string> ParameterNames, Dictionary<string, string> Units, List<PivotRow> Rows);
}
