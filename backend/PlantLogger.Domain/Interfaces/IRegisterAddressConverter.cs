using PlantLogger.Domain.Enums;

namespace PlantLogger.Domain.Interfaces;

public interface IRegisterAddressConverter
{
    /// <summary>
    /// Converts an operator-facing address to a zero-based protocol offset for NModbus.
    /// </summary>
    ushort ToProtocolAddress(int displayAddress, AddressConvention convention, ModbusFunctionCode functionCode);

    /// <summary>
    /// Converts a zero-based protocol offset back to a human-facing display address.
    /// </summary>
    int ToDisplayAddress(ushort protocolAddress, AddressConvention convention, ModbusFunctionCode functionCode);
}
