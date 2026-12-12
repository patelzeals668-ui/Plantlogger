using PlantLogger.Domain.Enums;

namespace PlantLogger.Domain.ValueObjects;

public sealed class DecodedValue
{
    public decimal? EngineeringValue { get; init; }
    public double? RawNumeric { get; init; }
    public ReadingQuality Quality { get; init; }
    public string? ErrorMessage { get; init; }

    public static DecodedValue Good(decimal value, double raw) => new()
    {
        EngineeringValue = value,
        RawNumeric = raw,
        Quality = ReadingQuality.Good
    };

    public static DecodedValue Simulated(decimal value) => new()
    {
        EngineeringValue = value,
        RawNumeric = (double)value,
        Quality = ReadingQuality.Simulated
    };

    public static DecodedValue Failure(string message) => new()
    {
        Quality = ReadingQuality.CommunicationFailure,
        ErrorMessage = message
    };
}
