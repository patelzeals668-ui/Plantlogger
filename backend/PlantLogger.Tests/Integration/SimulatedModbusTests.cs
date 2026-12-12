using FluentAssertions;
using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;
using PlantLogger.Domain.Services;
using PlantLogger.Infrastructure.Modbus;
using PlantLogger.Infrastructure.Simulation;

namespace PlantLogger.Tests.Integration;

public class SimulatedModbusTests
{
    [Fact]
    public async Task SimulatedClient_ReadsSeededFloat()
    {
        await using var client = new SimulatedModbusClient();
        await client.ConnectAsync("127.0.0.1", 502, 1000);
        var regs = await client.ReadHoldingRegistersAsync(1, 0, 2);
        var decoder = new RegisterDecoder();
        var mapping = new PlcRegisterMapping
        {
            DataType = RegisterDataType.Float32,
            WordOrder = WordOrder.HighLow,
            ByteOrder = ByteOrder.BigEndian,
            ScalingFactor = 1m
        };
        var decoded = decoder.Decode(mapping, regs);
        decoded.EngineeringValue.Should().Be(25.5m);
    }

    [Fact]
    public async Task SimulatedClient_Disconnect_FailsReads()
    {
        await using var client = new SimulatedModbusClient();
        await client.ConnectAsync("127.0.0.1", 502, 1000);
        client.SimulateDisconnect(true);
        var act = async () => await client.ReadHoldingRegistersAsync(1, 0, 1);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public void RegisterReader_GroupsContiguousRegisters()
    {
        var converter = new RegisterAddressConverter();
        var decoder = new RegisterDecoder();
        var reader = new RegisterReader(converter, decoder);

        var plcId = Guid.NewGuid();
        var mappings = new List<PlcRegisterMapping>
        {
            new() { PlcId = plcId, FunctionCode = ModbusFunctionCode.ReadHoldingRegisters, RegisterAddress = 40001, AddressConvention = AddressConvention.ModbusReference, DataType = RegisterDataType.Float32 },
            new() { PlcId = plcId, FunctionCode = ModbusFunctionCode.ReadHoldingRegisters, RegisterAddress = 40003, AddressConvention = AddressConvention.ModbusReference, DataType = RegisterDataType.Float32 },
        };

        var groups = reader.BuildReadGroups(mappings);
        groups.Should().HaveCount(1);
        groups[0].RegisterCount.Should().Be(4);
    }
}
