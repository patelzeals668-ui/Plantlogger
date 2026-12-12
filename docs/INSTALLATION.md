# Installation

## Prerequisites

1. Install a supported Windows 10/11 release and current Windows updates.
2. Install Microsoft Edge WebView2 Runtime. The Evergreen Runtime is suitable for most installations; use the supported offline installer for isolated networks.
3. Install SQL Server Express or obtain access to a compatible SQL Server instance. Confirm the instance name and authentication policy with the administrator.
4. For hardware mode, configure the S7-1200 Modbus TCP server in TIA Portal and confirm PLC IP, port, Unit ID, register areas, and firewall rules with the PLC programmer.

## Build from source

Install .NET 10 SDK and Node.js on a development workstation:

```powershell
cd frontend
npm ci
npm run build
cd ..
dotnet restore PlantLogger.sln
dotnet test PlantLogger.sln
dotnet publish backend/PlantLogger.Desktop/PlantLogger.Desktop.csproj -c Release -r win-x64 --self-contained true
```

Use the required runtime identifier for the target Windows architecture. Self-contained publishing bundles .NET, not WebView2 or SQL Server. Build output is under `backend/PlantLogger.Desktop/bin/Release/net10.0-windows/win-x64/publish`.

## First launch

Start `PlantLogger.exe`. In first-run setup, enter the actual SQL Server instance and database name. Windows Integrated authentication is preferred for a local installation. Use **Test connection**, then **Connect and prepare database** to apply versioned migrations and seed the example parameter definitions. Credentials entered for SQL authentication are protected with Windows DPAPI for the current user.

Configure PLC communication and test the Modbus connection. Edit mappings with addresses/data types supplied by the controls programmer. Test each mapping before hardware logging. Start logging only after checking the live values and quality status.

For development-only workflows, switch to simulation mode; simulated readings are marked separately. Normal operation does not require VS Code, Node.js, a Vite server, or internet access.
