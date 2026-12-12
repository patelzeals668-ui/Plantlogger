using Microsoft.Extensions.Logging;
using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;
using PlantLogger.Application.Validation;
using PlantLogger.Domain.Entities;

namespace PlantLogger.Application.Services;

public sealed class PlcConfigurationService
{
    private readonly IPlcConfigurationRepository _repo;
    private readonly IModbusConnectionService _modbus;
    private readonly IEventPublisher _events;
    private readonly ILogger<PlcConfigurationService> _logger;

    public PlcConfigurationService(
        IPlcConfigurationRepository repo,
        IModbusConnectionService modbus,
        IEventPublisher events,
        ILogger<PlcConfigurationService> logger)
    {
        _repo = repo;
        _modbus = modbus;
        _events = events;
        _logger = logger;
    }

    public async Task<PlcConfigurationDto?> GetActiveAsync(CancellationToken ct = default)
    {
        var entity = await _repo.GetActiveAsync(ct);
        return entity is null ? null : Map(entity);
    }

    public async Task<PlcConfigurationDto> SaveAsync(SavePlcConfigurationRequest request, CancellationToken ct = default)
    {
        var errors = Validators.ValidatePlcConfiguration(request);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        var existing = request.Id.HasValue
            ? await _repo.GetByIdAsync(request.Id.Value, ct)
            : await _repo.GetActiveAsync(ct);

        var entity = existing ?? new PlcConfiguration();
        entity.Name = request.Name.Trim();
        entity.Manufacturer = request.Manufacturer.Trim();
        entity.Model = request.Model.Trim();
        entity.IpAddress = request.IpAddress.Trim();
        entity.Port = request.Port;
        entity.UnitId = request.UnitId;
        entity.ConnectionTimeoutMs = request.ConnectionTimeoutMs;
        entity.RequestTimeoutMs = request.RequestTimeoutMs;
        entity.ReconnectionIntervalMs = request.ReconnectionIntervalMs;
        entity.IsSimulationMode = request.IsSimulationMode;
        entity.IsActive = true;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        entity = await _repo.UpsertAsync(entity, ct);
        _logger.LogInformation("PLC configuration saved for {Name} at {Ip}:{Port}", entity.Name, entity.IpAddress, entity.Port);
        _events.Publish("PLC_STATUS_CHANGED", Map(entity));
        return Map(entity);
    }

    public async Task<ConnectionTestResultDto> TestConnectionAsync(CancellationToken ct = default)
    {
        var config = await _repo.GetActiveAsync(ct)
            ?? throw new InvalidOperationException("No PLC configuration found. Save configuration first.");
        return await _modbus.TestConnectionAsync(config, ct);
    }

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        var config = await _repo.GetActiveAsync(ct)
            ?? throw new InvalidOperationException("No PLC configuration found.");
        await _modbus.ConnectAsync(config, ct);
        _events.Publish("PLC_STATUS_CHANGED", new { state = _modbus.State.ToString() });
    }

    public async Task DisconnectAsync(CancellationToken ct = default)
    {
        await _modbus.DisconnectAsync(ct);
        _events.Publish("PLC_STATUS_CHANGED", new { state = _modbus.State.ToString() });
    }

    private static PlcConfigurationDto Map(PlcConfiguration e) => new(
        e.Id, e.Name, e.Manufacturer, e.Model, e.IpAddress, e.Port, e.UnitId,
        e.ConnectionTimeoutMs, e.RequestTimeoutMs, e.ReconnectionIntervalMs,
        e.IsActive, e.IsSimulationMode, e.LastSuccessfulCommunicationUtc);
}
