using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PlantLogger.Application.Interfaces;
using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Infrastructure.Persistence;

public sealed class DatabaseMigrationService : IDatabaseMigrationService
{
    private readonly IDbContextFactory<PlantLoggerDbContext> _factory;
    private readonly ILogger<DatabaseMigrationService> _logger;

    public DatabaseMigrationService(IDbContextFactory<PlantLoggerDbContext> factory, ILogger<DatabaseMigrationService> logger)
    {
        _factory = factory;
        _logger = logger;
    }

    public async Task EnsureCreatedAndMigratedAsync(string connectionString, CancellationToken ct = default)
    {
        await using var context = await _factory.CreateDbContextAsync(ct);
        context.Database.SetConnectionString(connectionString);

        _logger.LogInformation("Applying EF Core migrations...");
        await context.Database.MigrateAsync(ct);
        _logger.LogInformation("Migrations applied successfully.");
    }

    public async Task<IReadOnlyList<string>> GetPendingMigrationsAsync(string connectionString, CancellationToken ct = default)
    {
        await using var context = await _factory.CreateDbContextAsync(ct);
        context.Database.SetConnectionString(connectionString);
        return (await context.Database.GetPendingMigrationsAsync(ct)).ToArray();
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await using var context = await _factory.CreateDbContextAsync(ct);

        if (await context.PlcConfigurations.AnyAsync(ct))
        {
            _logger.LogInformation("Seed skipped — PLC configuration already exists.");
            return;
        }

        var plc = new PlcConfiguration
        {
            Name = "Unconfigured PLC",
            Manufacturer = "Siemens",
            Model = "S7-1200",
            IpAddress = "0.0.0.0",
            Port = 502,
            UnitId = 1,
            IsSimulationMode = false,
            IsActive = true
        };

        // Example mappings — hardware addresses are UNVERIFIED until tested against the customer PLC.
        var seeds = new (string Name, string Display, string Unit, int Address, int Sort)[]
        {
            ("Temperature", "Temperature", "°C", 40001, 1),
            ("Pressure", "Pressure", "bar", 40003, 2),
            ("FlowRate", "Flow Rate", "L/min", 40005, 3),
            ("MotorSpeed", "Motor Speed", "RPM", 40007, 4)
        };

        context.PlcConfigurations.Add(plc);

        foreach (var s in seeds)
        {
            var param = new PlcParameter
            {
                PlcId = plc.Id,
                Name = s.Name,
                DisplayName = s.Display,
                Unit = s.Unit,
                SortOrder = s.Sort,
                Description = "Seed example — hardware address unverified."
            };
            var mapping = new PlcRegisterMapping
            {
                PlcId = plc.Id,
                ParameterId = param.Id,
                FunctionCode = ModbusFunctionCode.ReadHoldingRegisters,
                RegisterAddress = s.Address,
                AddressConvention = AddressConvention.ModbusReference,
                DataType = RegisterDataType.Float32,
                WordOrder = WordOrder.HighLow,
                ByteOrder = ByteOrder.BigEndian,
                ScalingFactor = 1m,
                Offset = 0m,
                IsEnabled = true,
                HardwareVerified = false,
                Notes = "UNVERIFIED example address. Confirm with PLC programmer before production use."
            };
            param.Id = mapping.ParameterId;
            context.PlcParameters.Add(param);
            context.PlcRegisterMappings.Add(mapping);
        }

        context.ApplicationSettings.AddRange(
            new ApplicationSetting { Key = "LoggingIntervalSeconds", Value = "60", Description = "Default logging interval" },
            new ApplicationSetting { Key = "AutoStartLogging", Value = "false", Description = "Auto-start logger on launch" },
            new ApplicationSetting { Key = "RetentionDays", Value = "365", Description = "Data retention days" });

        await context.SaveChangesAsync(ct);
        _logger.LogInformation("Seed data created with 4 unverified example parameters.");
    }
}
