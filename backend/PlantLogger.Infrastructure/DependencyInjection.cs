using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PlantLogger.Application.Interfaces;
using PlantLogger.Infrastructure.Configuration;
using PlantLogger.Infrastructure.Export;
using PlantLogger.Infrastructure.Modbus;
using PlantLogger.Infrastructure.Persistence;
using PlantLogger.Infrastructure.Persistence.Repositories;

namespace PlantLogger.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string? connectionString = null)
    {
        services.AddSingleton<SecureConfigurationStore>();
        services.AddSingleton<ISecureConfigurationStore>(sp => sp.GetRequiredService<SecureConfigurationStore>());
        services.AddSingleton<IConnectionStringBuilder, ConnectionStringBuilderService>();
        services.AddSingleton<IDatabaseConnectionTester, DatabaseConnectionTester>();

        services.AddSingleton<IDbContextFactory<PlantLoggerDbContext>>(sp =>
            new ConfigurableDbContextFactory(
                sp.GetRequiredService<SecureConfigurationStore>(),
                sp.GetRequiredService<IConnectionStringBuilder>(),
                connectionString));

        services.AddSingleton<Func<string>>(sp =>
        {
            return () =>
            {
                var store = sp.GetRequiredService<SecureConfigurationStore>();
                var builder = sp.GetRequiredService<IConnectionStringBuilder>();
                return store.GetConnectionStringAsync(builder).GetAwaiter().GetResult()
                       ?? throw new InvalidOperationException("Database connection string is not configured.");
            };
        });

        services.AddSingleton<IPlcConfigurationRepository, PlcConfigurationRepository>();
        services.AddSingleton<IRegisterMappingRepository, RegisterMappingRepository>();
        services.AddSingleton<IProcessReadingRepository, ProcessReadingRepository>();
        services.AddSingleton<IPendingReadingRepository, PendingReadingRepository>();
        services.AddSingleton<IApplicationLogRepository, ApplicationLogRepository>();
        services.AddSingleton<ISettingsRepository, SettingsRepository>();
        services.AddSingleton<IDatabaseMigrationService, DatabaseMigrationService>();
        services.AddSingleton<IExportService, ExportService>();
        services.AddSingleton<IBackupService, BackupService>();
        services.AddSingleton<IModbusConnectionService, ModbusConnectionService>();

        return services;
    }
}
