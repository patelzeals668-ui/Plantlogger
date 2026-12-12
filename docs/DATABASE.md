# Database

PlantLogger stores operational data in SQL Server. It uses EF Core for schema lifecycle and migrations, and Dapper for bounded historical queries. `DATETIME2` values are UTC by convention; the UI converts them for display. Numeric values use `DECIMAL(18,6)`.

## Tables

- `PLCConfigurations` — communication and active-source settings.
- `PLCParameters` — operator-facing parameter metadata.
- `PLCRegisterMappings` — Modbus function, address convention, decoder, scaling, and verification state.
- `ProcessReadings` — timestamped quality-tagged process values and source (`PLC` or `SIMULATION`).
- `PendingReadings` — durable retry rows in the configured database.
- `ApplicationLogs` — searchable application events.
- `ApplicationSettings` — database-backed settings.

Unique constraints prevent duplicate readings within a collection batch and duplicate parameter mappings. Historical indexes support PLC/parameter/date filtering. Existing readings retain foreign-key protection when mappings are removed.

## Backups

Use **Settings → Data management → Back up database** and select an access-controlled destination. Restore is destructive to current database contents and requires operator confirmation; stop logging and verify the backup before restore. Use the supported SQL Server backup/restore procedure and account for SQL Server service-account filesystem permissions.

The pending-reading table shares the configured SQL Server database. It cannot provide durable outage buffering when that SQL Server itself is unavailable; see [troubleshooting](TROUBLESHOOTING.md).
