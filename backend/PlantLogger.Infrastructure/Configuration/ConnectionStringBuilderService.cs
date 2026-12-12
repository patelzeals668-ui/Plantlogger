using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Infrastructure.Configuration;

public sealed class ConnectionStringBuilderService : IConnectionStringBuilder
{
    public string Build(SaveDatabaseSettingsRequest settings)
    {
        if (settings.AuthenticationMode == AuthenticationMode.WindowsIntegrated)
        {
            return $"Server={settings.ServerInstance};Database={settings.DatabaseName};Integrated Security=True;TrustServerCertificate=True;Encrypt=True;";
        }

        return $"Server={settings.ServerInstance};Database={settings.DatabaseName};User Id={settings.Username};Password={settings.Password};TrustServerCertificate=True;Encrypt=True;";
    }

    public string BuildMasked(SaveDatabaseSettingsRequest settings)
    {
        if (settings.AuthenticationMode == AuthenticationMode.WindowsIntegrated)
            return Build(settings);

        return $"Server={settings.ServerInstance};Database={settings.DatabaseName};User Id={settings.Username};Password=****;TrustServerCertificate=True;Encrypt=True;";
    }
}
