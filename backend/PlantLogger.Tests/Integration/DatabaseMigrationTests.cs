using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;
using PlantLogger.Infrastructure.Configuration;
using PlantLogger.Infrastructure.Persistence;
using PlantLogger.Infrastructure.Persistence.Repositories;

namespace PlantLogger.Tests.Integration;

public sealed class DatabaseMigrationTests
{
    [SqlServerFact]
    public async Task Migration_seed_and_retried_insert_are_safe()
    {
        var connectionString = Environment.GetEnvironmentVariable("PLANTLOGGER_TEST_CONNECTION")
            ?? throw new InvalidOperationException("The SQL Server test connection is required.");
        var factory = new ConfigurableDbContextFactory(
            new SecureConfigurationStore(),
            new ConnectionStringBuilderService(),
            connectionString);
        var migrations = new DatabaseMigrationService(factory, NullLogger<DatabaseMigrationService>.Instance);

        await migrations.EnsureCreatedAndMigratedAsync(connectionString);
        await migrations.SeedAsync();

        await using var db = await factory.CreateDbContextAsync();
        var mappings = await db.PlcRegisterMappings.AsNoTracking().ToListAsync();
        Assert.Equal(4, mappings.Count);
        Assert.All(mappings, mapping => Assert.False(mapping.HardwareVerified));

        var plc = await db.PlcConfigurations.SingleAsync();
        var parameter = await db.PlcParameters.OrderBy(value => value.SortOrder).FirstAsync();
        var reading = new ProcessReading
        {
            PlcId = plc.Id,
            ParameterId = parameter.Id,
            RecordTimeUtc = DateTime.UtcNow,
            NumericValue = 25.5m,
            Quality = ReadingQuality.Simulated,
            CollectionBatchId = Guid.NewGuid(),
            DataSource = "SIMULATION"
        };
        var repository = new ProcessReadingRepository(factory, () => connectionString);

        await repository.InsertBatchAsync([reading]);
        await repository.InsertBatchAsync([reading]);

        Assert.Equal(1, await db.ProcessReadings.CountAsync(value => value.CollectionBatchId == reading.CollectionBatchId));
    }

    private sealed class SqlServerFactAttribute : FactAttribute
    {
        public SqlServerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PLANTLOGGER_TEST_CONNECTION")))
                Skip = "Set PLANTLOGGER_TEST_CONNECTION to a disposable SQL Server database to run this integration test.";
        }
    }
}
