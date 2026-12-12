using PlantLogger.Domain.Enums;

namespace PlantLogger.Domain.Entities;

public class PlcRegisterMapping
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlcId { get; set; }
    public Guid ParameterId { get; set; }
    public ModbusFunctionCode FunctionCode { get; set; } = ModbusFunctionCode.ReadHoldingRegisters;
    public int RegisterAddress { get; set; }
    public AddressConvention AddressConvention { get; set; } = AddressConvention.ModbusReference;
    public RegisterDataType DataType { get; set; } = RegisterDataType.Float32;
    public WordOrder WordOrder { get; set; } = WordOrder.HighLow;
    public ByteOrder ByteOrder { get; set; } = ByteOrder.BigEndian;
    public decimal ScalingFactor { get; set; } = 1m;
    public decimal Offset { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool HardwareVerified { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public PlcConfiguration? Plc { get; set; }
    public PlcParameter? Parameter { get; set; }
}
