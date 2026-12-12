using PlantLogger.Domain.Enums;
using PlantLogger.Domain.Interfaces;

namespace PlantLogger.Infrastructure.Simulation;

/// <summary>
/// Deterministic simulated Modbus client for development and automated tests.
/// Not a substitute for hardware acceptance testing.
/// </summary>
public sealed class SimulatedModbusClient : IModbusClient
{
    private bool _connected;
    private bool _forceDisconnect;
    private readonly Dictionary<ushort, ushort> _holding = new();
    private readonly Dictionary<ushort, ushort> _input = new();

    public bool IsConnected => _connected && !_forceDisconnect;
    public ConnectionState State =>
        _forceDisconnect ? ConnectionState.Faulted :
        _connected ? ConnectionState.Simulated : ConnectionState.Disconnected;

    public SimulatedModbusClient()
    {
        SeedDefaults();
    }

    public void SeedDefaults()
    {
        // Deterministic Float32 values in HighLow / BigEndian for addresses 0,2,4,6 (40001,40003,40005,40007)
        WriteFloat(_holding, 0, 25.5f);   // Temperature
        WriteFloat(_holding, 2, 1.85f);   // Pressure
        WriteFloat(_holding, 4, 120.0f);  // Flow
        WriteFloat(_holding, 6, 1450.0f); // Motor speed
    }

    public void SimulateDisconnect(bool disconnect) => _forceDisconnect = disconnect;

    public void SetHoldingFloat(ushort protocolAddress, float value) => WriteFloat(_holding, protocolAddress, value);

    public Task ConnectAsync(string ipAddress, int port, int timeoutMs, CancellationToken cancellationToken = default)
    {
        _connected = true;
        _forceDisconnect = false;
        return Task.CompletedTask;
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        _connected = false;
        return Task.CompletedTask;
    }

    public Task<ushort[]> ReadHoldingRegistersAsync(byte unitId, ushort startAddress, ushort count, CancellationToken cancellationToken = default)
    {
        EnsureConnected();
        return Task.FromResult(ReadBlock(_holding, startAddress, count));
    }

    public Task<ushort[]> ReadInputRegistersAsync(byte unitId, ushort startAddress, ushort count, CancellationToken cancellationToken = default)
    {
        EnsureConnected();
        return Task.FromResult(ReadBlock(_input, startAddress, count));
    }

    private void EnsureConnected()
    {
        if (!IsConnected)
            throw new InvalidOperationException("Simulated PLC is disconnected.");
    }

    private static ushort[] ReadBlock(Dictionary<ushort, ushort> map, ushort start, ushort count)
    {
        var result = new ushort[count];
        for (ushort i = 0; i < count; i++)
        {
            var addr = (ushort)(start + i);
            result[i] = map.TryGetValue(addr, out var v) ? v : (ushort)0;
        }
        return result;
    }

    private static void WriteFloat(Dictionary<ushort, ushort> map, ushort address, float value)
    {
        var bytes = BitConverter.GetBytes(value);
        if (BitConverter.IsLittleEndian)
            Array.Reverse(bytes);
        map[address] = (ushort)((bytes[0] << 8) | bytes[1]);
        map[(ushort)(address + 1)] = (ushort)((bytes[2] << 8) | bytes[3]);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
