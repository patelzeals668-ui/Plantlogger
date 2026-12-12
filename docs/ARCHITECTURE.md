# Architecture

PlantLogger is a modular monolith. The React/TypeScript frontend is hosted in WinForms WebView2 and communicates only through the allowlisted JSON request/response/event protocol in `DesktopBridge.cs` and `frontend/src/api/desktopBridge.ts`.

## Backend boundaries

- **Domain:** persistence entities, Modbus enums, address conversion and register decoding.
- **Application:** use-case services, validation, collection orchestration, historical queries, and DTO contracts.
- **Infrastructure:** NModbus TCP client, simulator, EF Core SQL Server schema/migrations, Dapper history queries, DPAPI configuration storage, and CSV/XLSX generation.
- **Desktop:** application lifetime, DI composition, WebView2 navigation restriction, file dialogs, and bridge dispatch.

Database and PLC operations are not implemented in React. The collection service owns its polling loop and publishes readings/events independent of the selected screen. PLC access is read-only.

## Runtime flow

1. Desktop starts, loads local frontend files using the `https://plantlogger.local` virtual host, and loads DPAPI-protected local settings.
2. Initial setup tests SQL Server access and applies EF migrations before seeding.
3. Operator configures the PLC and independently configures register mappings.
4. An operator starts the logger or enables auto-start. The service reads only enabled, successfully tested hardware mappings (or explicit simulated mappings in simulation mode).
5. Values are decoded, scaled, quality-tagged, stored with UTC timestamps, and published to WebView2 listeners.
6. Historical screens use paginated parameterized Dapper queries; exports use the selected date range and optional parameter IDs.

## Trust boundaries and assumptions

Incoming bridge requests are operation-allowlisted and correlated by request ID. WebView2 navigation is restricted to the local virtual host; DevTools are disabled in release. Passwords are protected for the current Windows user using DPAPI and are not intentionally logged. SQL Server and PLC configuration are local operator inputs, not project defaults. Verify all deployment security settings on the target workstation.
