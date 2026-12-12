# Troubleshooting

## WebView2 fails to start

Install or repair Microsoft Edge WebView2 Runtime, then restart the workstation. Confirm the published `wwwroot/index.html` exists. The local virtual-host content must be bundled with the executable.

## Database connection or migration failure

Check the installed SQL Server instance name, service status, network access, database permissions, authentication mode, and SQL Server encryption policy. Use **Test connection** and review the sanitized error. Migrations are not automatically downgraded. Take a backup before retrying against an existing database.

## Modbus connection test fails

Verify PC/PLC IP routing, subnet, firewall, port, Unit ID, CPU/firmware support, and that the S7-1200 Modbus TCP server has been configured in TIA Portal. The test issues a real read request; a reachable TCP port alone is insufficient.

## A mapping fails or has an implausible value

Confirm function code, reference-vs-offset convention, PLC memory mapping, number format, signedness, byte/word order, scaling, and offset with the PLC programmer. The app does not silently substitute zero for failed reads. Failed quality is retained; stale values are not current measurements.

## Pending storage / database outage

Pending readings are stored in SQL Server's `PendingReadings` table and retried. They cannot survive a complete SQL Server outage as a durable queue because their storage is the same unavailable database. Restore database connectivity and verify the resulting readings before relying on recovery.

## Logs

Rolling application log files are stored under `%LOCALAPPDATA%\\PlantLogger\\logs`. Do not send logs externally without checking them for site-specific details.
