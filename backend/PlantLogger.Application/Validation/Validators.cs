using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using PlantLogger.Application.DTOs;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Application.Validation;

public static class Validators
{
    private static readonly Regex IpRegex = new(
        @"^(?:(?:25[0-5]|2[0-4]\d|[01]?\d\d?)\.){3}(?:25[0-5]|2[0-4]\d|[01]?\d\d?)$",
        RegexOptions.Compiled);

    public static IReadOnlyList<string> ValidatePlcConfiguration(SavePlcConfigurationRequest request)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.Name))
            errors.Add("PLC name is required.");
        if (string.IsNullOrWhiteSpace(request.IpAddress) || !IpRegex.IsMatch(request.IpAddress.Trim()))
            errors.Add("A valid IPv4 address is required.");
        if (request.Port is < 1 or > 65535)
            errors.Add("Port must be between 1 and 65535.");
        if (request.UnitId is < 1 or > 247)
            errors.Add("Unit ID must be between 1 and 247.");
        if (request.ConnectionTimeoutMs is < 500 or > 60000)
            errors.Add("Connection timeout must be between 500 and 60000 ms.");
        if (request.RequestTimeoutMs is < 200 or > 60000)
            errors.Add("Request timeout must be between 200 and 60000 ms.");
        if (request.ReconnectionIntervalMs is < 1000 or > 300000)
            errors.Add("Reconnection interval must be between 1000 and 300000 ms.");

        return errors;
    }

    public static IReadOnlyList<string> ValidateRegisterMapping(SaveRegisterMappingRequest request)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.ParameterName))
            errors.Add("Parameter name is required.");
        if (string.IsNullOrWhiteSpace(request.DisplayName))
            errors.Add("Display name is required.");
        if (!Enum.IsDefined(request.FunctionCode))
            errors.Add("Function code must be 03 (Holding) or 04 (Input).");
        if (request.RegisterAddress < 0)
            errors.Add("Register address cannot be negative.");
        if (request.ScalingFactor == 0)
            errors.Add("Scaling factor cannot be zero.");

        var registerCount = request.DataType switch
        {
            RegisterDataType.Int16 or RegisterDataType.UInt16 or RegisterDataType.Boolean => 1,
            RegisterDataType.Int32 or RegisterDataType.UInt32 or RegisterDataType.Float32 => 2,
            RegisterDataType.Int64 or RegisterDataType.UInt64 or RegisterDataType.Float64 => 4,
            _ => 0
        };

        if (registerCount == 0)
            errors.Add("Unsupported data type.");

        // Max Modbus read size typically 125 registers; validate single mapping stays within bounds
        if (registerCount > 125)
            errors.Add("Register count exceeds maximum Modbus PDU size.");

        try
        {
            var converter = new Domain.Services.RegisterAddressConverter();
            converter.ToProtocolAddress(request.RegisterAddress, request.AddressConvention, request.FunctionCode);
        }
        catch (Exception ex)
        {
            errors.Add(ex.Message);
        }

        return errors;
    }

    public static IReadOnlyList<string> ValidateDatabaseSettings(SaveDatabaseSettingsRequest request)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(request.ServerInstance))
            errors.Add("SQL Server instance is required.");
        if (string.IsNullOrWhiteSpace(request.DatabaseName))
            errors.Add("Database name is required.");
        if (!IsValidSqlIdentifier(request.DatabaseName))
            errors.Add("Database name contains invalid characters.");
        if (request.AuthenticationMode == AuthenticationMode.SqlAuthentication)
        {
            if (string.IsNullOrWhiteSpace(request.Username))
                errors.Add("SQL username is required for SQL authentication.");
        }
        return errors;
    }

    public static bool IsValidSqlIdentifier(string name) =>
        Regex.IsMatch(name, @"^[A-Za-z_][A-Za-z0-9_]*$");

    public static bool TryParseIp(string ip, out IPAddress address) =>
        IPAddress.TryParse(ip, out address!) && address.AddressFamily == AddressFamily.InterNetwork;
}
