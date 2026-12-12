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
    private readonly object _sync = new();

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

    public async Task ConnectAsync(PlcConfiguration config, CancellationToken ct = default)
    {
        await DisconnectAsync(ct);
        _config = config;
        _client = CreateClient(config);
        SetState(config.IsSimulationMode ? ConnectionState.Connecting : ConnectionState.Connecting);

        if (_client is NModbusClient nmodbus)
            nmodbus.SetRequestTimeout(config.RequestTimeoutMs);

        await _client.ConnectAsync(config.IpAddress, config.Port, config.ConnectionTimeoutMs, ct);
        SetState(config.IsSimulationMode ? ConnectionState.Simulated : ConnectionState.Connected);
        LastSuccessfulCommunicationUtc = DateTime.UtcNow;
        _logger.LogInformation("PLC connection established ({Mode})", config.IsSimulationMode ? "SIMULATION" : "HARDWARE");
    }

    public async Task DisconnectAsync(CancellationToken ct = default)
    {
        if (_client is not null)
        {
            await _client.DisconnectAsync(ct);
            await _client.DisposeAsync();
            _client = null;
        }
        SetState(ConnectionState.Disconnected);
    }

    public async Task<ConnectionTestResultDto> TestConnectionAsync(PlcConfiguration config, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        IModbusClient? temp = null;
        try
        {
            temp = CreateClient(config);
            if (temp is NModbusClient n) n.SetRequestTimeout(config.RequestTimeoutMs);
            await temp.ConnectAsync(config.IpAddress, config.Port, config.ConnectionTimeoutMs, ct);

            // Actual Modbus operation — not merely TCP connect
            _ = await temp.ReadHoldingRegistersAsync(config.UnitId, 0, 1, ct);
            sw.Stop();
            LastSuccessfulCommunicationUtc = DateTime.UtcNow;
            return new ConnectionTestResultDto(true,
                config.IsSimulationMode
                    ? "Simulation Modbus read succeeded."
                    : "Modbus holding register read succeeded.",
                (int)sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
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

    public async Task<RegisterTestResultDto> TestRegisterAsync(PlcConfiguration config, PlcRegisterMapping mapping, CancellationToken ct = default)
    {
        try
        {
            await EnsureConnectedAsync(config, ct);
            var addr = _reader.GetProtocolAddress(mapping);
            var count = (ushort)_reader.GetCount(mapping);
            var registers = mapping.FunctionCode == ModbusFunctionCode.ReadHoldingRegisters
                ? await _client!.ReadHoldingRegistersAsync(config.UnitId, addr, count, ct)
                : await _client!.ReadInputRegistersAsync(config.UnitId, addr, count, ct);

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
        catch (Exception ex)
        {
            return new RegisterTestResultDto(false, null, mapping.Parameter?.Unit, ReadingQuality.CommunicationFailure,
                ex.Message, null);
        }
    }

    public async Task<IReadOnlyList<(PlcRegisterMapping Mapping, DecodedValue Value)>> ReadEnabledMappingsAsync(
        PlcConfiguration config,
        IReadOnlyList<PlcRegisterMapping> mappings,
        CancellationToken ct = default)
    {
        var results = new List<(PlcRegisterMapping, DecodedValue)>();
        try
        {
            await EnsureConnectedAsync(config, ct);
            var groups = _reader.BuildReadGroups(mappings);

            foreach (var group in groups)
            {
                ushort[] registers;
                try
                {
                    registers = group.FunctionCode == ModbusFunctionCode.ReadHoldingRegisters
                        ? await _client!.ReadHoldingRegistersAsync(config.UnitId, group.StartAddress, (ushort)group.RegisterCount, ct)
                        : await _client!.ReadInputRegistersAsync(config.UnitId, group.StartAddress, (ushort)group.RegisterCount, ct);
                }
                catch (Exception ex)
                {
                    foreach (var item in group.Items)
                        results.Add((item.Mapping, DecodedValue.Failure(ex.Message)));
                    continue;
                }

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
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed reading mappings");
            foreach (var m in mappings)
                results.Add((m, DecodedValue.Failure(ex.Message)));
        }

        return results;
    }

    private async Task EnsureConnectedAsync(PlcConfiguration config, CancellationToken ct)
    {
        if (_client is not null && _client.IsConnected && _config?.Id == config.Id &&
            _config.IsSimulationMode == config.IsSimulationMode)
            return;
        await ConnectAsync(config, ct);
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
