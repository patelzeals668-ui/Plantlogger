using System.Buffers.Binary;
using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;
using PlantLogger.Domain.Interfaces;
using PlantLogger.Domain.ValueObjects;

namespace PlantLogger.Domain.Services;

public sealed class RegisterDecoder : IRegisterDecoder
{
    public int GetRegisterCount(RegisterDataType dataType) => dataType switch
    {
        RegisterDataType.Int16 or RegisterDataType.UInt16 or RegisterDataType.Boolean => 1,
        RegisterDataType.Int32 or RegisterDataType.UInt32 or RegisterDataType.Float32 => 2,
        RegisterDataType.Int64 or RegisterDataType.UInt64 or RegisterDataType.Float64 => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(dataType))
    };

    public DecodedValue Decode(PlcRegisterMapping mapping, ushort[] registers)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        ArgumentNullException.ThrowIfNull(registers);

        var needed = GetRegisterCount(mapping.DataType);
        if (registers.Length < needed)
        {
            return DecodedValue.Failure($"Expected {needed} register(s), received {registers.Length}.");
        }

        try
        {
            var ordered = ApplyWordOrder(registers.AsSpan(0, needed).ToArray(), mapping.WordOrder, needed);
            var raw = DecodeRaw(ordered, mapping.DataType, mapping.ByteOrder);
            var engineering = (decimal)raw * mapping.ScalingFactor + mapping.Offset;
            return DecodedValue.Good(engineering, raw);
        }
        catch (Exception ex)
        {
            return DecodedValue.Failure($"Decode failed: {ex.Message}");
        }
    }

    private static ushort[] ApplyWordOrder(ushort[] words, WordOrder order, int count)
    {
        if (count <= 1 || order == WordOrder.HighLow)
            return words;

        // LowHigh: reverse word sequence (e.g. [Hi, Lo] -> [Lo, Hi] for 32-bit)
        var reversed = new ushort[count];
        for (var i = 0; i < count; i++)
            reversed[i] = words[count - 1 - i];
        return reversed;
    }

    private static double DecodeRaw(ushort[] words, RegisterDataType dataType, ByteOrder byteOrder)
    {
        Span<byte> bytes = stackalloc byte[words.Length * 2];
        for (var i = 0; i < words.Length; i++)
        {
            var w = words[i];
            if (byteOrder == ByteOrder.BigEndian)
            {
                bytes[i * 2] = (byte)(w >> 8);
                bytes[i * 2 + 1] = (byte)(w & 0xFF);
            }
            else
            {
                bytes[i * 2] = (byte)(w & 0xFF);
                bytes[i * 2 + 1] = (byte)(w >> 8);
            }
        }

        return dataType switch
        {
            RegisterDataType.Int16 => BinaryPrimitives.ReadInt16BigEndian(bytes),
            RegisterDataType.UInt16 => BinaryPrimitives.ReadUInt16BigEndian(bytes),
            RegisterDataType.Int32 => BinaryPrimitives.ReadInt32BigEndian(bytes),
            RegisterDataType.UInt32 => BinaryPrimitives.ReadUInt32BigEndian(bytes),
            RegisterDataType.Float32 => BinaryPrimitives.ReadSingleBigEndian(bytes),
            RegisterDataType.Int64 => BinaryPrimitives.ReadInt64BigEndian(bytes),
            RegisterDataType.UInt64 => BinaryPrimitives.ReadUInt64BigEndian(bytes),
            RegisterDataType.Float64 => BinaryPrimitives.ReadDoubleBigEndian(bytes),
            RegisterDataType.Boolean => (BinaryPrimitives.ReadUInt16BigEndian(bytes) & 1) == 1 ? 1.0 : 0.0,
            _ => throw new ArgumentOutOfRangeException(nameof(dataType))
        };
    }
}
