using PlantLogger.Domain.Enums;

namespace PlantLogger.Domain.Entities;

public class ProcessReading
{
    public long ReadingId { get; set; }
    public Guid PlcId { get; set; }
    public Guid ParameterId { get; set; }
    public DateTime RecordTimeUtc { get; set; }
    public decimal? NumericValue { get; set; }
    public ReadingQuality Quality { get; set; }
    public Guid CollectionBatchId { get; set; }
    public string DataSource { get; set; } = "PLC"; // PLC | SIMULATION
    public string? ErrorMessage { get; set; }

    public PlcConfiguration? Plc { get; set; }
    public PlcParameter? Parameter { get; set; }
}
