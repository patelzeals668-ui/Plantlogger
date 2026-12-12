namespace PlantLogger.Domain.Enums;

/// <summary>
/// Multi-register word ordering for 32/64-bit values.
/// HighLow = high word first (big-endian words).
/// LowHigh = low word first (little-endian words).
/// </summary>
public enum WordOrder
{
    HighLow = 0,
    LowHigh = 1
}
