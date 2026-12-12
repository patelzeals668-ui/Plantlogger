using Microsoft.Extensions.DependencyInjection;
using PlantLogger.Application.Interfaces;
using PlantLogger.Application.Services;
using PlantLogger.Domain.Interfaces;
using PlantLogger.Domain.Services;

namespace PlantLogger.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<IRegisterAddressConverter, RegisterAddressConverter>();
        services.AddSingleton<IRegisterDecoder, RegisterDecoder>();
        services.AddSingleton<IEventPublisher, InMemoryEventPublisher>();
        services.AddSingleton<IDataLoggingService, DataLoggingService>();
        services.AddSingleton<DataLoggingService>(sp => (DataLoggingService)sp.GetRequiredService<IDataLoggingService>());

        services.AddScoped<PlcConfigurationService>();
        services.AddScoped<RegisterMappingService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<HistoricalDataService>();
        services.AddScoped<SettingsService>();

        return services;
    }
}

public sealed class InMemoryEventPublisher : IEventPublisher
{
    public event EventHandler<DTOs.BridgeEvent>? EventPublished;

    public void Publish(string eventType, object? payload)
    {
        EventPublished?.Invoke(this, new DTOs.BridgeEvent(eventType, payload, DateTime.UtcNow));
    }
}
