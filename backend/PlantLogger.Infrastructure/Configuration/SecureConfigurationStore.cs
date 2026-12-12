using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Infrastructure.Configuration;

/// <summary>
/// Persists sensitive settings under LocalApplicationData using DPAPI (CurrentUser scope).
/// </summary>
public sealed class SecureConfigurationStore : ISecureConfigurationStore
{
    private readonly string _root;
    private readonly string _dbFile;
    private readonly string _settingsFile;

    public SecureConfigurationStore()
    {
        _root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlantLogger");
        Directory.CreateDirectory(_root);
        _dbFile = Path.Combine(_root, "database.settings.dpapi");
        _settingsFile = Path.Combine(_root, "app.settings.dpapi");
    }

    public Task<bool> HasDatabaseSettingsAsync(CancellationToken ct = default) =>
        Task.FromResult(File.Exists(_dbFile));

    public async Task SaveDatabaseSettingsAsync(SaveDatabaseSettingsRequest settings, CancellationToken ct = default)
    {
        var password = settings.Password;
        if (settings.AuthenticationMode == AuthenticationMode.SqlAuthentication &&
            string.IsNullOrEmpty(password) &&
            File.Exists(_dbFile))
        {
            try
            {
                var existingBytes = await File.ReadAllBytesAsync(_dbFile, ct);
                var existingJson = Encoding.UTF8.GetString(
                    ProtectedData.Unprotect(existingBytes, null, DataProtectionScope.CurrentUser));
                var existing = JsonSerializer.Deserialize<StoredDb>(existingJson);
                if (existing is not null &&
                    existing.AuthenticationMode == settings.AuthenticationMode &&
                    string.Equals(existing.ServerInstance, settings.ServerInstance, StringComparison.Ordinal) &&
                    string.Equals(existing.DatabaseName, settings.DatabaseName, StringComparison.Ordinal) &&
                    string.Equals(existing.Username, settings.Username, StringComparison.Ordinal))
                {
                    password = existing.Password;
                }
            }
            catch (CryptographicException)
            {
                // Allow recovery by replacing a configuration that cannot be decrypted.
            }
            catch (JsonException)
            {
                // Allow recovery by replacing a malformed configuration file.
            }
        }

        var dto = new StoredDb
        {
            ServerInstance = settings.ServerInstance,
            DatabaseName = settings.DatabaseName,
            AuthenticationMode = settings.AuthenticationMode,
            Username = settings.Username,
            Password = password
        };
        var json = JsonSerializer.Serialize(dto);
        var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser);
        await File.WriteAllBytesAsync(_dbFile, protectedBytes, ct);
    }

    public async Task<DatabaseSettingsDto?> LoadDatabaseSettingsAsync(CancellationToken ct = default)
    {
        if (!File.Exists(_dbFile)) return null;
        try
        {
            var bytes = await File.ReadAllBytesAsync(_dbFile, ct);
            var json = Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser));
            var dto = JsonSerializer.Deserialize<StoredDb>(json);
            if (dto is null) return null;
            return new DatabaseSettingsDto(
                dto.ServerInstance,
                dto.DatabaseName,
                dto.AuthenticationMode,
                dto.Username,
                !string.IsNullOrEmpty(dto.Password),
                false,
                null);
        }
        catch
        {
            return null;
        }
    }

    public async Task SaveSettingAsync(string key, string value, CancellationToken ct = default)
    {
        var map = await LoadMapAsync(ct);
        map[key] = value;
        await SaveMapAsync(map, ct);
    }

    public async Task<string?> LoadSettingAsync(string key, CancellationToken ct = default)
    {
        var map = await LoadMapAsync(ct);
        return map.TryGetValue(key, out var v) ? v : null;
    }

    /// <summary>
    /// Reconstructs a usable connection string including password from protected store.
    /// </summary>
    public async Task<string?> GetConnectionStringAsync(IConnectionStringBuilder builder, CancellationToken ct = default)
    {
        if (!File.Exists(_dbFile)) return null;
        var bytes = await File.ReadAllBytesAsync(_dbFile, ct);
        var json = Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser));
        var dto = JsonSerializer.Deserialize<StoredDb>(json);
        if (dto is null) return null;
        return builder.Build(new SaveDatabaseSettingsRequest(
            dto.ServerInstance, dto.DatabaseName, dto.AuthenticationMode, dto.Username, dto.Password));
    }

    private async Task<Dictionary<string, string>> LoadMapAsync(CancellationToken ct)
    {
        if (!File.Exists(_settingsFile)) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var bytes = await File.ReadAllBytesAsync(_settingsFile, ct);
            var json = Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser));
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                   ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private async Task SaveMapAsync(Dictionary<string, string> map, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(map);
        var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser);
        await File.WriteAllBytesAsync(_settingsFile, protectedBytes, ct);
    }

    private sealed class StoredDb
    {
        public string ServerInstance { get; set; } = "";
        public string DatabaseName { get; set; } = "";
        public AuthenticationMode AuthenticationMode { get; set; }
        public string? Username { get; set; }
        public string? Password { get; set; }
    }
}
