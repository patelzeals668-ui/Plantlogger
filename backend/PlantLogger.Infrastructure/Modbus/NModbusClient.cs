using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using NModbus;
using PlantLogger.Domain.Enums;
using PlantLogger.Domain.Interfaces;

namespace PlantLogger.Infrastructure.Modbus;

/// <summary>
/// Thread-safe Modbus TCP client. All operations are serialized via a semaphore.
/// Do not share the underlying master across concurrent callers without this lock.
/// </summary>
public sealed class NModbusClient : IModbusClient
{
    private readonly ILogger<NModbusClient> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private TcpClient? _tcp;
    private IModbusMaster? _master;
    private int _requestTimeoutMs = 2000;

    public bool IsConnected => State == ConnectionState.Connected && _tcp?.Connected == true && _master is not null;
    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;

    public NModbusClient(ILogger<NModbusClient> logger) => _logger = logger;

    public async Task ConnectAsync(string ipAddress, int port, int timeoutMs, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            State = ConnectionState.Connecting;
            await DisposeConnectionAsync();

            _tcp = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);
            await _tcp.ConnectAsync(ipAddress, port, timeoutCts.Token);

            var factory = new ModbusFactory();
            _master = factory.CreateMaster(_tcp);
            _master.Transport.ReadTimeout = _requestTimeoutMs;
            _master.Transport.WriteTimeout = _requestTimeoutMs;
            State = ConnectionState.Connected;
            _logger.LogInformation("Modbus TCP connected to {Ip}:{Port}", ipAddress, port);
        }
        catch
        {
            State = ConnectionState.Faulted;
            await DisposeConnectionAsync();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void SetRequestTimeout(int timeoutMs) => _requestTimeoutMs = timeoutMs;

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await DisposeConnectionAsync();
            State = ConnectionState.Disconnected;
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<ushort[]> ReadHoldingRegistersAsync(byte unitId, ushort startAddress, ushort count, CancellationToken cancellationToken = default) =>
        ReadAsync(() => _master!.ReadHoldingRegisters(unitId, startAddress, count), cancellationToken);

    public Task<ushort[]> ReadInputRegistersAsync(byte unitId, ushort startAddress, ushort count, CancellationToken cancellationToken = default) =>
        ReadAsync(() => _master!.ReadInputRegisters(unitId, startAddress, count), cancellationToken);

    private async Task<ushort[]> ReadAsync(Func<ushort[]> read, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_master is null || _tcp?.Connected != true)
                throw new InvalidOperationException("Modbus client is not connected.");

            // NModbus sync API — run on thread pool to avoid blocking UI; still serialized by gate
            var registers = await Task.Run(read, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return registers;
        }
        catch
        {
            State = ConnectionState.Faulted;
            // A failed or cancelled transaction may leave the TCP stream out of sync.
            // Discard it so the next acquisition opens a fresh connection.
            await DisposeConnectionAsync();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private Task DisposeConnectionAsync()
    {
        try { _master?.Dispose(); } catch { /* ignore */ }
        _master = null;
        try { _tcp?.Close(); _tcp?.Dispose(); } catch { /* ignore */ }
        _tcp = null;
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        _gate.Dispose();
    }
}
