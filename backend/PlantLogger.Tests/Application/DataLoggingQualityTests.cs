using FluentAssertions;
using PlantLogger.Domain.Enums;
using PlantLogger.Domain.ValueObjects;

namespace PlantLogger.Tests.Application;

public class DataLoggingQualityTests
{
    [Fact]
    public void CommunicationFailure_DoesNotProduceZeroValue()
    {
        var decoded = DecodedValue.Failure("timeout");
        decoded.EngineeringValue.Should().BeNull();
        decoded.Quality.Should().Be(ReadingQuality.CommunicationFailure);
    }

    [Fact]
    public void Simulated_IsDistinctFromGood()
    {
        var decoded = DecodedValue.Simulated(42m);
        decoded.Quality.Should().Be(ReadingQuality.Simulated);
        decoded.EngineeringValue.Should().Be(42m);
    }
}
