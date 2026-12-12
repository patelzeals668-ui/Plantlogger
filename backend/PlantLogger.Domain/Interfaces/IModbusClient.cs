using PlantLogger.Domain.Enums;

namespace PlantLogger.Domain.Interfaces;

public interface IModbusClient : IAsyncDisposable
{
    bool IsConnected { get; }
    ConnectionState State { get; }
    Task ConnectAsync(string ipAddress, int port, int timeoutMs, CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);
    Task<ushort[]> ReadHoldingRegistersAsync(byte unitId, ushort startAddress, ushort count, CancellationToken cancellationToken = default);
    Task<ushort[]> ReadInputRegistersAsync(byte unitId, ushort startAddress, ushort count, CancellationToken cancellationToken = default);
}
