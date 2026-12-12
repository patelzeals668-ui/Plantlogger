# PlantLogger

PlantLogger is a Windows desktop application for read-only Modbus TCP data acquisition, SQL Server persistence, live monitoring, historical queries, and report export. The current workspace contains the .NET 10 WinForms/WebView2 host, React/Vite frontend, EF Core SQL Server migrations, Dapper repositories, NModbus integration, a simulator, and automated tests.

> **Hardware warning:** PLC register addresses, data types, byte/word order, scaling, and Siemens Modbus server settings are examples only. Confirm them with the PLC programmer and test every mapping before production collection. PlantLogger does not write to the PLC. Collection runs only while the desktop application is running.

## Requirements

- Windows 10/11 with a supported .NET 10 runtime, or a self-contained publish.
- Microsoft Edge WebView2 Runtime.
- SQL Server Express or another compatible SQL Server instance.
- Node.js/npm only for frontend development and production builds.
- PLC network access and an S7-1200 configured as a Modbus TCP server for hardware operation.

## Build and run

```powershell
cd frontend
npm ci
npm run build
cd ..
dotnet test PlantLogger.sln
dotnet build PlantLogger.sln -c Release
dotnet run --project backend/PlantLogger.Desktop
```

On first launch, open **Settings → Configure database** (or `/setup`), enter the actual SQL Server instance, test it, and apply migrations. Configure the PLC and verify mappings before enabling hardware logging. For UI and workflow checks, enable the clearly labelled simulator.

The desktop project includes `frontend/dist` in its build and publish output when it exists. See [deployment](docs/DEPLOYMENT.md), [installation](docs/INSTALLATION.md), and [testing](docs/TESTING.md).

## Project map

- `frontend/` — React 19, TypeScript, Vite, router, charts, and desktop bridge.
- `backend/PlantLogger.Domain/` — entities, enums, address conversion, decoding.
- `backend/PlantLogger.Application/` — services, DTOs, validation, orchestration.
- `backend/PlantLogger.Infrastructure/` — Modbus, SQL Server, migrations, exports, simulator.
- `backend/PlantLogger.Desktop/` — WinForms host and constrained WebView2 bridge.
- `backend/PlantLogger.Tests/` — unit and simulator tests.
- `installer/` — Inno Setup installer definition.

## Operational limitations

- The logger is active only while `PlantLogger.exe` is open.
- PLC acceptance requires a real S7-1200 and confirmed TIA Portal configuration.
- SQL migration execution requires an available SQL Server instance; no SQL Server instance was available for acceptance testing in the development environment.
- An installer binary is not checked in; build it with Inno Setup after publishing the application.
