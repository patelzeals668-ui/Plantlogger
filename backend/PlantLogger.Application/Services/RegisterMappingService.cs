using Microsoft.Extensions.Logging;
using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;
using PlantLogger.Application.Validation;
using PlantLogger.Domain.Entities;

namespace PlantLogger.Application.Services;

public sealed class RegisterMappingService
{
    private readonly IRegisterMappingRepository _repo;
    private readonly IPlcConfigurationRepository _plcRepo;
    private readonly IModbusConnectionService _modbus;
    private readonly ILogger<RegisterMappingService> _logger;

    public RegisterMappingService(
        IRegisterMappingRepository repo,
        IPlcConfigurationRepository plcRepo,
        IModbusConnectionService modbus,
        ILogger<RegisterMappingService> logger)
    {
        _repo = repo;
        _plcRepo = plcRepo;
        _modbus = modbus;
        _logger = logger;
    }

    public async Task<IReadOnlyList<RegisterMappingDto>> GetAllAsync(Guid? plcId = null, bool enabledOnly = false, string? search = null, CancellationToken ct = default)
    {
        var plc = plcId.HasValue
            ? await _plcRepo.GetByIdAsync(plcId.Value, ct)
            : await _plcRepo.GetActiveAsync(ct);

        if (plc is null)
            return Array.Empty<RegisterMappingDto>();

        var mappings = await _repo.GetByPlcAsync(plc.Id, enabledOnly, ct);
        IEnumerable<PlcRegisterMapping> query = mappings;

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(m =>
                (m.Parameter?.Name?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (m.Parameter?.DisplayName?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false) ||
                m.RegisterAddress.ToString().Contains(s));
        }

        return query.Select(Map).ToList();
    }

    public async Task<RegisterMappingDto> SaveAsync(SaveRegisterMappingRequest request, CancellationToken ct = default)
    {
        var errors = Validators.ValidateRegisterMapping(request);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        PlcRegisterMapping mapping;
        PlcParameter parameter;

        if (request.Id.HasValue)
        {
            mapping = await _repo.GetByIdAsync(request.Id.Value, ct)
                ?? throw new InvalidOperationException("Mapping not found.");
            parameter = mapping.Parameter ?? new PlcParameter { Id = mapping.ParameterId, PlcId = mapping.PlcId };
        }
        else
        {
            mapping = new PlcRegisterMapping
            {
                PlcId = request.PlcId,
                ParameterId = request.ParameterId ?? Guid.NewGuid()
            };
            parameter = new PlcParameter
            {
                Id = mapping.ParameterId,
                PlcId = request.PlcId
            };
        }

        parameter.Name = request.ParameterName.Trim();
        parameter.DisplayName = request.DisplayName.Trim();
        parameter.Unit = request.Unit?.Trim() ?? string.Empty;
        parameter.IsEnabled = request.IsEnabled;

        mapping.FunctionCode = request.FunctionCode;
        mapping.RegisterAddress = request.RegisterAddress;
        mapping.AddressConvention = request.AddressConvention;
        mapping.DataType = request.DataType;
        mapping.WordOrder = request.WordOrder;
        mapping.ByteOrder = request.ByteOrder;
        mapping.ScalingFactor = request.ScalingFactor;
        mapping.Offset = request.Offset;
        mapping.IsEnabled = request.IsEnabled;
        mapping.Notes = request.Notes;
        mapping.UpdatedAtUtc = DateTime.UtcNow;
        // Saving without a successful hardware test keeps HardwareVerified false
        if (!request.Id.HasValue)
            mapping.HardwareVerified = false;

        var saved = await _repo.UpsertAsync(mapping, parameter, ct);
        _logger.LogInformation("Register mapping saved for parameter {Name} @ {Address}", parameter.Name, mapping.RegisterAddress);
        return Map(saved);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await _repo.DeleteAsync(id, ct);
        _logger.LogInformation("Register mapping {Id} deleted", id);
    }

    public async Task SetEnabledAsync(Guid id, bool enabled, CancellationToken ct = default)
    {
        await _repo.SetEnabledAsync(id, enabled, ct);
    }

    public async Task<RegisterTestResultDto> TestReadAsync(Guid mappingId, CancellationToken ct = default)
    {
        var mapping = await _repo.GetByIdAsync(mappingId, ct)
            ?? throw new InvalidOperationException("Mapping not found.");
        var plc = await _plcRepo.GetByIdAsync(mapping.PlcId, ct)
            ?? throw new InvalidOperationException("PLC configuration not found.");

        var result = await _modbus.TestRegisterAsync(plc, mapping, ct);
        if (result.Success)
            await _repo.MarkVerifiedAsync(mappingId, ct);

        return result;
    }

    private static RegisterMappingDto Map(PlcRegisterMapping m) => new(
        m.Id, m.PlcId, m.ParameterId,
        m.Parameter?.Name ?? string.Empty,
        m.Parameter?.DisplayName ?? string.Empty,
        m.Parameter?.Unit ?? string.Empty,
        m.FunctionCode, m.RegisterAddress, m.AddressConvention,
        m.DataType, m.WordOrder, m.ByteOrder,
        m.ScalingFactor, m.Offset, m.IsEnabled, m.HardwareVerified, m.Notes);
}
