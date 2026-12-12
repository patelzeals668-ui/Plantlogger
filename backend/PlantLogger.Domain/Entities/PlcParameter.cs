namespace PlantLogger.Domain.Entities;

public class PlcParameter
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlcId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public PlcConfiguration? Plc { get; set; }
    public PlcRegisterMapping? RegisterMapping { get; set; }
    public ICollection<ProcessReading> Readings { get; set; } = new List<ProcessReading>();
}
