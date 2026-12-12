namespace PlantLogger.Domain.Enums;

/// <summary>
/// Supported Modbus function codes for read operations (v1.0 — reads only).
/// </summary>
public enum ModbusFunctionCode : byte
{
    ReadHoldingRegisters = 3,
    ReadInputRegisters = 4
}
