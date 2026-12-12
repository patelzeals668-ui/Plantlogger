# Testing

## Automated checks

Run:

```powershell
dotnet test PlantLogger.sln
cd frontend
npm ci
npm run build
```

The .NET suite covers register conversion/decoding, mapping validation, logging quality behavior, simulator communication, plus an opt-in SQL Server migration/seed/idempotent-insert test. Results: **31 unit/simulator tests passed, 0 failed** in the default run; one SQL test is skipped unless `PLANTLOGGER_TEST_CONNECTION` points to a disposable database. With that variable set on a local SQL Server, the migration/seed/retry integration test also passed (**1 passed, 0 failed**). The SQL test database was removed after the run. The frontend production build and TypeScript check succeeded; chart code is split into its own bundle.

## Database startup and recovery checks

These scenarios require a Windows desktop run with WebView2 and SQL Server. Use a disposable database for migration checks; never delete or reset a user's existing database.

1. Fresh install: open PlantLogger, configure SQL Server, prepare the schema, finish setup, then restart.
2. Valid saved configuration: restart and confirm the dashboard opens only after connection and migration readiness succeed.
3. Invalid instance or unavailable SQL Server: restart and confirm PlantLogger opens the database setup route with the saved non-sensitive values and a recovery message.
4. Failed SQL authentication: confirm the error is actionable, the password is never prefilled or displayed, and a replacement password can be entered.
5. Reconnection: restore SQL Server availability, test and prepare the saved configuration, then confirm normal dashboard access after restart.
6. Confirm SQL Server status is distinct from PLC status and that data logging cannot start while SQL Server is unavailable or migrations are pending.

## Not validated in this environment

- SQL Server Express was not available; SQL migration and repository behavior was validated against local SQL Server Developer Edition, not Express.
- No physical Siemens S7-1200 was available. PLC networking, TIA Portal configuration, actual memory map, scaling, and values require commissioning.
- No Inno Setup compiler was available; installer source exists but no installer binary or validation is claimed.
- WebView2 desktop runtime/UI interaction was not exercised end-to-end from this environment.

Simulation is useful for workflows and deterministic integration checks only; it is not hardware acceptance testing.
