using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PlantLogger.Infrastructure.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PlantLoggerDbContext>
{
    public PlantLoggerDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PlantLoggerDbContext>()
            .UseSqlServer(
                "Server=(localdb)\\MSSQLLocalDB;Database=PlantLogger;Integrated Security=True;TrustServerCertificate=True;",
                sql => sql.MigrationsAssembly(typeof(PlantLoggerDbContext).Assembly.FullName))
            .Options;
        return new PlantLoggerDbContext(options);
    }
}
