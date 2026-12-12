using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;
using PlantLogger.Domain.Interfaces;
using PlantLogger.Domain.Services;

namespace PlantLogger.Infrastructure.Modbus;

public sealed class RegisterReader
{
    private readonly IRegisterAddressConverter _addressConverter;
    private readonly IRegisterDecoder _decoder;

    public RegisterReader(IRegisterAddressConverter addressConverter, IRegisterDecoder decoder)
    {
        _addressConverter = addressConverter;
        _decoder = decoder;
    }

    public int GetCount(PlcRegisterMapping mapping) => _decoder.GetRegisterCount(mapping.DataType);

    public ushort GetProtocolAddress(PlcRegisterMapping mapping) =>
        _addressConverter.ToProtocolAddress(mapping.RegisterAddress, mapping.AddressConvention, mapping.FunctionCode);

    /// <summary>
    /// Groups contiguous compatible mappings to reduce Modbus round-trips.
    /// Groups never mix function codes or exceed maxRegistersPerRequest.
    /// </summary>
    public IReadOnlyList<ReadGroup> BuildReadGroups(IReadOnlyList<PlcRegisterMapping> mappings, int maxRegistersPerRequest = 125)
    {
        var groups = new List<ReadGroup>();
        var ordered = mappings
            .Select(m => (Mapping: m, Address: GetProtocolAddress(m), Count: GetCount(m)))
            .OrderBy(x => x.Mapping.FunctionCode)
            .ThenBy(x => x.Address)
            .ToList();

        ReadGroup? current = null;
        foreach (var item in ordered)
        {
            if (current is null ||
                current.FunctionCode != item.Mapping.FunctionCode ||
                item.Address > current.StartAddress + current.RegisterCount ||
                current.RegisterCount + (item.Address + item.Count - (current.StartAddress + current.RegisterCount)) > maxRegistersPerRequest ||
                item.Address < current.StartAddress + current.RegisterCount && item.Address != current.StartAddress + current.RegisterCount)
            {
                // Only merge if contiguous (next starts exactly where previous ends)
                if (current is not null &&
                    current.FunctionCode == item.Mapping.FunctionCode &&
                    item.Address == current.StartAddress + current.RegisterCount &&
                    current.RegisterCount + item.Count <= maxRegistersPerRequest)
                {
                    current.Items.Add(item);
                    current.RegisterCount += item.Count;
                    continue;
                }

                current = new ReadGroup(item.Mapping.FunctionCode, item.Address, item.Count);
                current.Items.Add(item);
                groups.Add(current);
            }
            else if (item.Address == current.StartAddress + current.RegisterCount &&
                     current.RegisterCount + item.Count <= maxRegistersPerRequest)
            {
                current.Items.Add(item);
                current.RegisterCount += item.Count;
            }
            else
            {
                current = new ReadGroup(item.Mapping.FunctionCode, item.Address, item.Count);
                current.Items.Add(item);
                groups.Add(current);
            }
        }

        return groups;
    }

    public Domain.ValueObjects.DecodedValue DecodeFromGroup(
        (PlcRegisterMapping Mapping, ushort Address, int Count) item,
        ReadGroup group,
        ushort[] groupRegisters)
    {
        var offset = item.Address - group.StartAddress;
        if (offset < 0 || offset + item.Count > groupRegisters.Length)
            return Domain.ValueObjects.DecodedValue.Failure("Register slice out of range for grouped read.");

        var slice = groupRegisters.AsSpan(offset, item.Count).ToArray();
        return _decoder.Decode(item.Mapping, slice);
    }

    public sealed class ReadGroup
    {
        public ReadGroup(ModbusFunctionCode functionCode, ushort startAddress, int registerCount)
        {
            FunctionCode = functionCode;
            StartAddress = startAddress;
            RegisterCount = registerCount;
        }

        public ModbusFunctionCode FunctionCode { get; }
        public ushort StartAddress { get; }
        public int RegisterCount { get; set; }
        public List<(PlcRegisterMapping Mapping, ushort Address, int Count)> Items { get; } = new();
    }
}
