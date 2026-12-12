using Microsoft.EntityFrameworkCore;
using PlantLogger.Application.Interfaces;
using PlantLogger.Infrastructure.Configuration;

namespace PlantLogger.Infrastructure.Persistence;

public sealed class ConfigurableDbContextFactory : IDbContextFactory<PlantLoggerDbContext>
{
    private readonly SecureConfigurationStore _store;
    private readonly IConnectionStringBuilder _connectionStringBuilder;
    private readonly string? _explicitConnectionString;

    public ConfigurableDbContextFactory(
        SecureConfigurationStore store,
        IConnectionStringBuilder connectionStringBuilder,
        string? explicitConnectionString)
    {
        _store = store;
        _connectionStringBuilder = connectionStringBuilder;
        _explicitConnectionString = explicitConnectionString;
    }

    public PlantLoggerDbContext CreateDbContext()
    {
        var connectionString = _explicitConnectionString
            ?? _store.GetConnectionStringAsync(_connectionStringBuilder).GetAwaiter().GetResult()
            ?? throw new InvalidOperationException("Database connection settings have not been configured.");
        var options = new DbContextOptionsBuilder<PlantLoggerDbContext>()
            .UseSqlServer(connectionString, sql =>
                sql.MigrationsAssembly(typeof(PlantLoggerDbContext).Assembly.FullName)
                    .EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null))
            .Options;

        return new PlantLoggerDbContext(options);
    }

    public Task<PlantLoggerDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CreateDbContext());
    }
}
