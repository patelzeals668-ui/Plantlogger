using FluentAssertions;
using PlantLogger.Domain.Enums;
using PlantLogger.Domain.Services;

namespace PlantLogger.Tests.Unit;

public class RegisterAddressConverterTests
{
    private readonly RegisterAddressConverter _sut = new();

    [Theory]
    [InlineData(40001, 0)]
    [InlineData(40003, 2)]
    [InlineData(40007, 6)]
    [InlineData(0, 0)]
    [InlineData(10, 10)]
    public void ToProtocolAddress_Holding_ModbusReference(int display, int expected)
    {
        var result = _sut.ToProtocolAddress(display, AddressConvention.ModbusReference, ModbusFunctionCode.ReadHoldingRegisters);
        result.Should().Be((ushort)expected);
    }

    [Theory]
    [InlineData(30001, 0)]
    [InlineData(30005, 4)]
    public void ToProtocolAddress_Input_ModbusReference(int display, int expected)
    {
        var result = _sut.ToProtocolAddress(display, AddressConvention.ModbusReference, ModbusFunctionCode.ReadInputRegisters);
        result.Should().Be((ushort)expected);
    }

    [Fact]
    public void ToProtocolAddress_ProtocolZeroBased_Passthrough()
    {
        _sut.ToProtocolAddress(42, AddressConvention.ProtocolZeroBased, ModbusFunctionCode.ReadHoldingRegisters)
            .Should().Be(42);
    }

    [Fact]
    public void ToDisplayAddress_RoundTrip_Holding()
    {
        var protocol = _sut.ToProtocolAddress(40005, AddressConvention.ModbusReference, ModbusFunctionCode.ReadHoldingRegisters);
        _sut.ToDisplayAddress(protocol, AddressConvention.ModbusReference, ModbusFunctionCode.ReadHoldingRegisters)
            .Should().Be(40005);
    }

    [Fact]
    public void ToProtocolAddress_InvalidHolding_Throws()
    {
        var act = () => _sut.ToProtocolAddress(35000, AddressConvention.ModbusReference, ModbusFunctionCode.ReadHoldingRegisters);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
