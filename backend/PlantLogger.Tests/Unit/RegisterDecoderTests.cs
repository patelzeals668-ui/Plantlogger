using FluentAssertions;
using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;
using PlantLogger.Domain.Services;

namespace PlantLogger.Tests.Unit;

public class RegisterDecoderTests
{
    private readonly RegisterDecoder _sut = new();

    private static PlcRegisterMapping Map(RegisterDataType type, WordOrder word = WordOrder.HighLow, ByteOrder bytes = ByteOrder.BigEndian, decimal scale = 1m, decimal offset = 0m) =>
        new()
        {
            DataType = type,
            WordOrder = word,
            ByteOrder = bytes,
            ScalingFactor = scale,
            Offset = offset
        };

    [Fact]
    public void Decode_Int16()
    {
        var result = _sut.Decode(Map(RegisterDataType.Int16), new ushort[] { 0xFFFE }); // -2
        result.Quality.Should().Be(ReadingQuality.Good);
        result.EngineeringValue.Should().Be(-2m);
    }

    [Fact]
    public void Decode_UInt16()
    {
        var result = _sut.Decode(Map(RegisterDataType.UInt16), new ushort[] { 65535 });
        result.EngineeringValue.Should().Be(65535m);
    }

    [Fact]
    public void Decode_Int32_HighLow()
    {
        // 0x00010002 = 65538
        var result = _sut.Decode(Map(RegisterDataType.Int32), new ushort[] { 0x0001, 0x0002 });
        result.EngineeringValue.Should().Be(65538m);
    }

    [Fact]
    public void Decode_Int32_LowHigh_WordOrder()
    {
        // Words provided as low, high — LowHigh reverses to high, low
        var result = _sut.Decode(Map(RegisterDataType.Int32, WordOrder.LowHigh), new ushort[] { 0x0002, 0x0001 });
        result.EngineeringValue.Should().Be(65538m);
    }

    [Fact]
    public void Decode_Float32()
    {
        // 25.5f big-endian IEEE754
        float value = 25.5f;
        var bytes = BitConverter.GetBytes(value);
        if (BitConverter.IsLittleEndian) Array.Reverse(bytes);
        var regs = new ushort[]
        {
            (ushort)((bytes[0] << 8) | bytes[1]),
            (ushort)((bytes[2] << 8) | bytes[3])
        };
        var result = _sut.Decode(Map(RegisterDataType.Float32), regs);
        result.EngineeringValue.Should().Be(25.5m);
    }

    [Fact]
    public void Decode_Float32_WithScalingAndOffset()
    {
        float value = 10f;
        var bytes = BitConverter.GetBytes(value);
        if (BitConverter.IsLittleEndian) Array.Reverse(bytes);
        var regs = new ushort[]
        {
            (ushort)((bytes[0] << 8) | bytes[1]),
            (ushort)((bytes[2] << 8) | bytes[3])
        };
        var result = _sut.Decode(Map(RegisterDataType.Float32, scale: 0.1m, offset: 5m), regs);
        result.EngineeringValue.Should().Be(6.0m); // 10 * 0.1 + 5
    }

    [Fact]
    public void Decode_Float64()
    {
        double value = 1234.5;
        var bytes = BitConverter.GetBytes(value);
        if (BitConverter.IsLittleEndian) Array.Reverse(bytes);
        var regs = new ushort[4];
        for (var i = 0; i < 4; i++)
            regs[i] = (ushort)((bytes[i * 2] << 8) | bytes[i * 2 + 1]);

        var result = _sut.Decode(Map(RegisterDataType.Float64), regs);
        result.EngineeringValue.Should().Be(1234.5m);
    }

    [Fact]
    public void Decode_Boolean()
    {
        _sut.Decode(Map(RegisterDataType.Boolean), new ushort[] { 1 }).EngineeringValue.Should().Be(1m);
        _sut.Decode(Map(RegisterDataType.Boolean), new ushort[] { 0 }).EngineeringValue.Should().Be(0m);
    }

    [Fact]
    public void Decode_InsufficientRegisters_ReturnsFailure()
    {
        var result = _sut.Decode(Map(RegisterDataType.Float32), new ushort[] { 1 });
        result.Quality.Should().Be(ReadingQuality.CommunicationFailure);
    }

    [Theory]
    [InlineData(RegisterDataType.Int16, 1)]
    [InlineData(RegisterDataType.Float32, 2)]
    [InlineData(RegisterDataType.Float64, 4)]
    public void GetRegisterCount(RegisterDataType type, int expected) =>
        _sut.GetRegisterCount(type).Should().Be(expected);
}
