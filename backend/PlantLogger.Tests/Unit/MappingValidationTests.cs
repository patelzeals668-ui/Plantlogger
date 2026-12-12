using FluentAssertions;
using PlantLogger.Application.DTOs;
using PlantLogger.Application.Validation;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Tests.Unit;

public class MappingValidationTests
{
    [Fact]
    public void ValidatePlc_RejectsBadIp()
    {
        var errors = Validators.ValidatePlcConfiguration(new SavePlcConfigurationRequest(
            null, "PLC", "Siemens", "S7-1200", "999.1.1.1", 502, 1, 3000, 2000, 5000, false));
        errors.Should().Contain(e => e.Contains("IPv4"));
    }

    [Fact]
    public void ValidatePlc_AcceptsValid()
    {
        var errors = Validators.ValidatePlcConfiguration(new SavePlcConfigurationRequest(
            null, "PLC", "Siemens", "S7-1200", "192.168.0.10", 502, 1, 3000, 2000, 5000, true));
        errors.Should().BeEmpty();
    }

    [Fact]
    public void ValidateMapping_RejectsZeroScale()
    {
        var errors = Validators.ValidateRegisterMapping(new SaveRegisterMappingRequest(
            null, Guid.NewGuid(), null, "Temp", "Temperature", "°C",
            ModbusFunctionCode.ReadHoldingRegisters, 40001, AddressConvention.ModbusReference,
            RegisterDataType.Float32, WordOrder.HighLow, ByteOrder.BigEndian, 0m, 0m, true, null));
        errors.Should().Contain(e => e.Contains("Scaling"));
    }

    [Fact]
    public void ValidateMapping_AcceptsSeedExample()
    {
        var errors = Validators.ValidateRegisterMapping(new SaveRegisterMappingRequest(
            null, Guid.NewGuid(), null, "Temperature", "Temperature", "°C",
            ModbusFunctionCode.ReadHoldingRegisters, 40001, AddressConvention.ModbusReference,
            RegisterDataType.Float32, WordOrder.HighLow, ByteOrder.BigEndian, 1m, 0m, true, null));
        errors.Should().BeEmpty();
    }
}
