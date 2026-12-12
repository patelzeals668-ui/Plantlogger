namespace PlantLogger.Domain.Enums;

public enum ConnectionState
{
    Disconnected = 0,
    Connecting = 1,
    Connected = 2,
    Reconnecting = 3,
    Faulted = 4,
    Simulated = 5
}
