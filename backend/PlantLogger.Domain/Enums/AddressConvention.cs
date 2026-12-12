namespace PlantLogger.Domain.Enums;

/// <summary>
/// How the operator-facing register address is interpreted.
/// ProtocolZeroBased: address as sent on the wire (0-based offset).
/// ModbusReference: traditional references such as 40001 / 30001.
/// </summary>
public enum AddressConvention
{
    ProtocolZeroBased = 0,
    ModbusReference = 1
}
