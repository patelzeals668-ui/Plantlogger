namespace PlantLogger.Domain.Entities;

public class PlcConfiguration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Siemens S7-1200";
    public string Manufacturer { get; set; } = "Siemens";
    public string Model { get; set; } = "S7-1200";
    public string IpAddress { get; set; } = "192.168.0.1";
    public int Port { get; set; } = 502;
    public byte UnitId { get; set; } = 1;
    public int ConnectionTimeoutMs { get; set; } = 3000;
    public int RequestTimeoutMs { get; set; } = 2000;
    public int ReconnectionIntervalMs { get; set; } = 5000;
    public bool IsActive { get; set; } = true;
    public bool IsSimulationMode { get; set; }
    public DateTime? LastSuccessfulCommunicationUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<PlcParameter> Parameters { get; set; } = new List<PlcParameter>();
    public ICollection<PlcRegisterMapping> RegisterMappings { get; set; } = new List<PlcRegisterMapping>();
}
