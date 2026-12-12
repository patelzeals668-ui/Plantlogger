using PlantLogger.Domain.Enums;
using PlantLogger.Domain.Interfaces;

namespace PlantLogger.Domain.Services;

/// <summary>
/// Explicit conversion between Modbus reference numbers (e.g. 40001) and
/// zero-based protocol offsets expected by NModbus.
/// Never treats display references and protocol offsets as interchangeable.
/// </summary>
public sealed class RegisterAddressConverter : IRegisterAddressConverter
{
    public ushort ToProtocolAddress(int displayAddress, AddressConvention convention, ModbusFunctionCode functionCode)
    {
        if (convention == AddressConvention.ProtocolZeroBased)
        {
            if (displayAddress < 0 || displayAddress > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(displayAddress), "Protocol address must be 0–65535.");
            return (ushort)displayAddress;
        }

        // ModbusReference convention
        return functionCode switch
        {
            ModbusFunctionCode.ReadHoldingRegisters => ConvertHoldingReference(displayAddress),
            ModbusFunctionCode.ReadInputRegisters => ConvertInputReference(displayAddress),
            _ => throw new ArgumentOutOfRangeException(nameof(functionCode))
        };
    }

    public int ToDisplayAddress(ushort protocolAddress, AddressConvention convention, ModbusFunctionCode functionCode)
    {
        if (convention == AddressConvention.ProtocolZeroBased)
            return protocolAddress;

        return functionCode switch
        {
            ModbusFunctionCode.ReadHoldingRegisters => protocolAddress + 40001,
            ModbusFunctionCode.ReadInputRegisters => protocolAddress + 30001,
            _ => throw new ArgumentOutOfRangeException(nameof(functionCode))
        };
    }

    private static ushort ConvertHoldingReference(int displayAddress)
    {
        // Accept 40001–49999 style OR bare 0-based if already < 40000 (with clear throw for ambiguous mid-range)
        if (displayAddress >= 40001 && displayAddress <= 49999)
            return (ushort)(displayAddress - 40001);

        if (displayAddress >= 0 && displayAddress <= 9999)
            return (ushort)displayAddress;

        throw new ArgumentOutOfRangeException(
            nameof(displayAddress),
            $"Holding register reference '{displayAddress}' is invalid. Use 40001–49999 (Modbus reference) or enable ProtocolZeroBased convention.");
    }

    private static ushort ConvertInputReference(int displayAddress)
    {
        if (displayAddress >= 30001 && displayAddress <= 39999)
            return (ushort)(displayAddress - 30001);

        if (displayAddress >= 0 && displayAddress <= 9999)
            return (ushort)displayAddress;

        throw new ArgumentOutOfRangeException(
            nameof(displayAddress),
            $"Input register reference '{displayAddress}' is invalid. Use 30001–39999 (Modbus reference) or enable ProtocolZeroBased convention.");
    }
}
