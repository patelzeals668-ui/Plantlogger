using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;
using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;
using PlantLogger.Domain.Interfaces;
using PlantLogger.Domain.ValueObjects;
using PlantLogger.Infrastructure.Simulation;

namespace PlantLogger.Infrastructure.Modbus;

public sealed class ModbusConnectionService : IModbusConnectionService, IAsyncDisposable
{
    private readonly ILogger<ModbusConnectionService> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IRegisterDecoder _decoder;
    private readonly IRegisterAddressConverter _addressConverter;
    private readonly RegisterReader _reader;
    private readonly SemaphoreSlim _connectionGate = new(1, 1);

    private IModbusClient? _client;
    private PlcConfiguration? _config;

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
    public DateTime? LastSuccessfulCommunicationUtc { get; private set; }
    public event EventHandler<ConnectionState>? StateChanged;

    public ModbusConnectionService(
        ILogger<ModbusConnectionService> logger,
        ILoggerFactory loggerFactory,
        IRegisterDecoder decoder,
        IRegisterAddressConverter addressConverter)
    {
        _logger = logger;
        _loggerFactory = loggerFactory;
        _decoder = decoder;
        _addressConverter = addressConverter;
        _reader = new RegisterReader(addressConverter, decoder);
    }

    public Task ConnectAsync(PlcConfiguration config, CancellationToken ct = default) =>
        WithConnectionLockAsync(() => ConnectCoreAsync(config, ct), ct);

    private async Task ConnectCoreAsync(PlcConfiguration config, CancellationToken ct)
    {
        await DisconnectCoreAsync(ct);
        _config = config;
        _client = CreateClient(config);
        SetState(ConnectionState.Connecting);

        if (_client is NModbusClient nmodbus)
            nmodbus.SetRequestTimeout(config.RequestTimeoutMs);

        try
        {
            await _client.ConnectAsync(config.IpAddress, config.Port, config.ConnectionTimeoutMs, ct);
            ct.ThrowIfCancellationRequested();
        }
        catch
        {
            await DisconnectCoreAsync(CancellationToken.None);
            SetState(ct.IsCancellationRequested ? ConnectionState.Disconnected : ConnectionState.Faulted);
            throw;
        }
        SetState(config.IsSimulationMode ? ConnectionState.Simulated : ConnectionState.Connected);
        _logger.LogInformation("PLC connection established ({Mode})", config.IsSimulationMode ? "SIMULATION" : "HARDWARE");
    }

    public Task DisconnectAsync(CancellationToken ct = default) =>
        WithConnectionLockAsync(() => DisconnectCoreAsync(ct), ct);

    private async Task DisconnectCoreAsync(CancellationToken ct)
    {
        if (_client is not null)
        {
            await _client.DisconnectAsync(ct);
            await _client.DisposeAsync();
            _client = null;
        }
        _config = null;
        SetState(ConnectionState.Disconnected);
    }

    public async Task<ConnectionTestResultDto> TestConnectionAsync(PlcConfiguration config, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        IModbusClient? temp = null;
        try
        {
            ct.ThrowIfCancellationRequested();
            temp = CreateClient(config);
            if (temp is NModbusClient n) n.SetRequestTimeout(config.RequestTimeoutMs);
            await temp.ConnectAsync(config.IpAddress, config.Port, config.ConnectionTimeoutMs, ct);

            // Actual Modbus operation — not merely TCP connect
            _ = await temp.ReadHoldingRegistersAsync(config.UnitId, 0, 1, ct);
            sw.Stop();
            ct.ThrowIfCancellationRequested();
            return new ConnectionTestResultDto(true,
                config.IsSimulationMode
                    ? "Simulation Modbus read succeeded."
                    : "Modbus holding register read succeeded.",
                (int)sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            sw.Stop();
            return new ConnectionTestResultDto(false, $"Modbus test failed: {ex.Message}", (int)sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
        finally
        {
            if (temp is not null) await temp.DisposeAsync();
        }
    }

    public Task<RegisterTestResultDto> TestRegisterAsync(PlcConfiguration config, PlcRegisterMapping mapping, CancellationToken ct = default) =>
        WithConnectionLockAsync(() => TestRegisterCoreAsync(config, mapping, ct), ct);

    private async Task<RegisterTestResultDto> TestRegisterCoreAsync(PlcConfiguration config, PlcRegisterMapping mapping, CancellationToken ct)
    {
        try
        {
            await EnsureConnectedAsync(config, ct);
            var addr = _reader.GetProtocolAddress(mapping);
            var count = (ushort)_reader.GetCount(mapping);
            var registers = mapping.FunctionCode == ModbusFunctionCode.ReadHoldingRegisters
                ? await _client!.ReadHoldingRegistersAsync(config.UnitId, addr, count, ct)
                : await _client!.ReadInputRegistersAsync(config.UnitId, addr, count, ct);

            ct.ThrowIfCancellationRequested();
            var decoded = _decoder.Decode(mapping, registers);
            LastSuccessfulCommunicationUtc = DateTime.UtcNow;

            if (decoded.Quality is ReadingQuality.Good or ReadingQuality.Simulated)
            {
                return new RegisterTestResultDto(true, decoded.EngineeringValue, mapping.Parameter?.Unit,
                    config.IsSimulationMode ? ReadingQuality.Simulated : ReadingQuality.Good,
                    "Register read successful.", registers);
            }

            return new RegisterTestResultDto(false, null, mapping.Parameter?.Unit, decoded.Quality,
                decoded.ErrorMessage ?? "Decode failed.", registers);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            if (_client is not null && !_client.IsConnected) SetState(ConnectionState.Faulted);
            throw;
        }
        catch (Exception ex)
        {
            if (_client?.IsConnected != true) SetState(ConnectionState.Faulted);
            return new RegisterTestResultDto(false, null, mapping.Parameter?.Unit, ReadingQuality.CommunicationFailure,
                ex.Message, null);
        }
    }

    public Task<IReadOnlyList<(PlcRegisterMapping Mapping, DecodedValue Value)>> ReadEnabledMappingsAsync(
        PlcConfiguration config,
        IReadOnlyList<PlcRegisterMapping> mappings,
        CancellationToken ct = default) =>
        WithConnectionLockAsync(() => ReadEnabledMappingsCoreAsync(config, mappings, ct), ct);

    private async Task<IReadOnlyList<(PlcRegisterMapping Mapping, DecodedValue Value)>> ReadEnabledMappingsCoreAsync(
        PlcConfiguration config, IReadOnlyList<PlcRegisterMapping> mappings, CancellationToken ct)
    {
        var results = new List<(PlcRegisterMapping, DecodedValue)>();
        try
        {
            await EnsureConnectedAsync(config, ct);
            var groups = _reader.BuildReadGroups(mappings);

            foreach (var group in groups)
            {
                ct.ThrowIfCancellationRequested();
                ushort[] registers;
                try
                {
                    if (_client?.IsConnected != true)
                        throw new InvalidOperationException("PLC connection lost during acquisition.");
                    registers = group.FunctionCode == ModbusFunctionCode.ReadHoldingRegisters
                        ? await _client!.ReadHoldingRegistersAsync(config.UnitId, group.StartAddress, (ushort)group.RegisterCount, ct)
                        : await _client!.ReadInputRegistersAsync(config.UnitId, group.StartAddress, (ushort)group.RegisterCount, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    if (_client?.IsConnected != true) SetState(ConnectionState.Faulted);
                    foreach (var item in group.Items)
                        results.Add((item.Mapping, DecodedValue.Failure(ex.Message)));
                    continue;
                }

                ct.ThrowIfCancellationRequested();
                foreach (var item in group.Items)
                {
                    var decoded = _reader.DecodeFromGroup(item, group, registers);
                    if (config.IsSimulationMode && decoded.Quality == ReadingQuality.Good)
                        decoded = DecodedValue.Simulated(decoded.EngineeringValue ?? 0);
                    results.Add((item.Mapping, decoded));
                }
            }

            if (results.Any(r => r.Item2.Quality is ReadingQuality.Good or ReadingQuality.Simulated))
                LastSuccessfulCommunicationUtc = DateTime.UtcNow;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            if (_client is not null && !_client.IsConnected) SetState(ConnectionState.Faulted);
            throw;
        }
        catch (Exception ex)
        {
            if (_client?.IsConnected != true) SetState(ConnectionState.Faulted);
            _logger.LogError(ex, "Failed reading mappings");
            foreach (var m in mappings)
                if (!results.Any(r => ReferenceEquals(r.Item1, m)))
                    results.Add((m, DecodedValue.Failure(ex.Message)));
        }

        return results;
    }

    private async Task EnsureConnectedAsync(PlcConfiguration config, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_client is not null && _client.IsConnected && _config?.Id == config.Id &&
            _config.IsSimulationMode == config.IsSimulationMode &&
            _config.IpAddress == config.IpAddress && _config.Port == config.Port &&
            _config.UnitId == config.UnitId && _config.RequestTimeoutMs == config.RequestTimeoutMs &&
            _config.ConnectionTimeoutMs == config.ConnectionTimeoutMs)
            return;
        await ConnectCoreAsync(config, ct);
    }

    private async Task WithConnectionLockAsync(Func<Task> operation, CancellationToken ct)
    {
        await _connectionGate.WaitAsync(ct);
        try { await operation(); }
        finally { _connectionGate.Release(); }
    }

    private async Task<T> WithConnectionLockAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        await _connectionGate.WaitAsync(ct);
        try { return await operation(); }
        finally { _connectionGate.Release(); }
    }

    private IModbusClient CreateClient(PlcConfiguration config)
    {
        if (config.IsSimulationMode)
            return new SimulatedModbusClient();
        return new NModbusClient(_loggerFactory.CreateLogger<NModbusClient>());
    }

    private void SetState(ConnectionState state)
    {
        State = state;
        StateChanged?.Invoke(this, state);
    }

    public async ValueTask DisposeAsync() => await DisconnectAsync();
}
