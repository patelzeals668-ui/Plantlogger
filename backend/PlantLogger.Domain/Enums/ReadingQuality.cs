namespace PlantLogger.Domain.Enums;

public enum ReadingQuality
{
    Good = 0,
    Uncertain = 1,
    Bad = 2,
    Stale = 3,
    CommunicationFailure = 4,
    NotConfigured = 5,
    Simulated = 6
}
