# Database migrations

The initial versioned EF Core migration is `20261125160705_InitialCreate`. The desktop's first-run workflow calls `Database.MigrateAsync()` and seeds definitions only after SQL Server has been tested. Migrations do not drop existing user tables or run an automatic downgrade.

## Apply / inspect migrations

Run on Windows with .NET 10 SDK and the EF CLI installed:

```powershell
dotnet tool install --global dotnet-ef --version 10.*
dotnet ef migrations list --project backend/PlantLogger.Infrastructure --startup-project backend/PlantLogger.Desktop
dotnet ef database update --project backend/PlantLogger.Infrastructure --startup-project backend/PlantLogger.Desktop
```

Supply a connection configured through the application or a protected deployment-specific configuration. Do not commit credentials. Before upgrading a production database, take a SQL Server backup and review the generated migration SQL:

```powershell
dotnet ef migrations script --project backend/PlantLogger.Infrastructure --startup-project backend/PlantLogger.Desktop
```

## Rollback

There is no automatic production rollback. Restore a verified pre-upgrade backup if rollback is required. `Down` migration methods are development aids and may remove application data; never downgrade a production database without a reviewed recovery plan.

The initial migration was applied successfully to a disposable local SQL Server Developer Edition database, checked for all seven required tables, and removed after verification. The automated migration/seed/retry integration test also passed against a disposable local SQL Server database. Validate the first-run workflow against the customer's SQL Server Express configuration before deployment.
