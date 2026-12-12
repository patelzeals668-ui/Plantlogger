using PlantLogger.Domain.Enums;

namespace PlantLogger.Domain.Entities;

/// <summary>
/// Durable queue for readings that failed to persist to ProcessReadings.
/// Prevents data loss during temporary database outages.
/// </summary>
public class PendingReading
{
    public long Id { get; set; }
    public Guid PlcId { get; set; }
    public Guid ParameterId { get; set; }
    public DateTime RecordTimeUtc { get; set; }
    public decimal? NumericValue { get; set; }
    public ReadingQuality Quality { get; set; }
    public Guid CollectionBatchId { get; set; }
    public string DataSource { get; set; } = "PLC";
    public string? ErrorMessage { get; set; }
    public int RetryCount { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastRetryUtc { get; set; }
}
