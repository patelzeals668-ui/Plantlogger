using Microsoft.EntityFrameworkCore;
using PlantLogger.Domain.Entities;

namespace PlantLogger.Infrastructure.Persistence;

public sealed class PlantLoggerDbContext : DbContext
{
    public PlantLoggerDbContext(DbContextOptions<PlantLoggerDbContext> options) : base(options) { }

    public DbSet<PlcConfiguration> PlcConfigurations => Set<PlcConfiguration>();
    public DbSet<PlcParameter> PlcParameters => Set<PlcParameter>();
    public DbSet<PlcRegisterMapping> PlcRegisterMappings => Set<PlcRegisterMapping>();
    public DbSet<ProcessReading> ProcessReadings => Set<ProcessReading>();
    public DbSet<PendingReading> PendingReadings => Set<PendingReading>();
    public DbSet<ApplicationLog> ApplicationLogs => Set<ApplicationLog>();
    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PlcConfiguration>(e =>
        {
            e.ToTable("PLCConfigurations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Manufacturer).HasMaxLength(100).IsRequired();
            e.Property(x => x.Model).HasMaxLength(100).IsRequired();
            e.Property(x => x.IpAddress).HasMaxLength(45).IsRequired();
            e.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
            e.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2");
            e.Property(x => x.LastSuccessfulCommunicationUtc).HasColumnType("datetime2");
            e.HasIndex(x => x.IsActive);
        });

        modelBuilder.Entity<PlcParameter>(e =>
        {
            e.ToTable("PLCParameters");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Unit).HasMaxLength(32).IsRequired();
            e.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
            e.HasIndex(x => new { x.PlcId, x.Name }).IsUnique();
            e.HasOne(x => x.Plc).WithMany(p => p.Parameters).HasForeignKey(x => x.PlcId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlcRegisterMapping>(e =>
        {
            e.ToTable("PLCRegisterMappings");
            e.HasKey(x => x.Id);
            e.Property(x => x.ScalingFactor).HasPrecision(18, 6);
            e.Property(x => x.Offset).HasPrecision(18, 6);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
            e.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2");
            e.HasIndex(x => new { x.PlcId, x.ParameterId }).IsUnique();
            e.HasIndex(x => new { x.PlcId, x.IsEnabled });
            e.HasOne(x => x.Plc).WithMany(p => p.RegisterMappings).HasForeignKey(x => x.PlcId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Parameter).WithOne(p => p.RegisterMapping).HasForeignKey<PlcRegisterMapping>(x => x.ParameterId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProcessReading>(e =>
        {
            e.ToTable("ProcessReadings");
            e.HasKey(x => x.ReadingId);
            e.Property(x => x.ReadingId).ValueGeneratedOnAdd();
            e.Property(x => x.NumericValue).HasPrecision(18, 6);
            e.Property(x => x.RecordTimeUtc).HasColumnType("datetime2");
            e.Property(x => x.DataSource).HasMaxLength(32).IsRequired();
            e.Property(x => x.ErrorMessage).HasMaxLength(1000);
            e.HasIndex(x => new { x.PlcId, x.RecordTimeUtc });
            e.HasIndex(x => new { x.ParameterId, x.RecordTimeUtc });
            e.HasIndex(x => x.CollectionBatchId);
            e.HasIndex(x => new { x.PlcId, x.ParameterId, x.RecordTimeUtc, x.CollectionBatchId })
                .IsUnique()
                .HasDatabaseName("IX_ProcessReadings_Dedup");
            e.HasOne(x => x.Plc).WithMany().HasForeignKey(x => x.PlcId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Parameter).WithMany(p => p.Readings).HasForeignKey(x => x.ParameterId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PendingReading>(e =>
        {
            e.ToTable("PendingReadings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.NumericValue).HasPrecision(18, 6);
            e.Property(x => x.RecordTimeUtc).HasColumnType("datetime2");
            e.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
            e.Property(x => x.LastRetryUtc).HasColumnType("datetime2");
            e.Property(x => x.DataSource).HasMaxLength(32);
            e.Property(x => x.ErrorMessage).HasMaxLength(1000);
            e.HasIndex(x => x.CreatedAtUtc);
            e.HasIndex(x => new { x.CollectionBatchId, x.ParameterId }).IsUnique();
        });

        modelBuilder.Entity<ApplicationLog>(e =>
        {
            e.ToTable("ApplicationLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.TimestampUtc).HasColumnType("datetime2");
            e.Property(x => x.Level).HasMaxLength(32).IsRequired();
            e.Property(x => x.EventType).HasMaxLength(100).IsRequired();
            e.Property(x => x.Message).HasMaxLength(2000).IsRequired();
            e.HasIndex(x => x.TimestampUtc);
            e.HasIndex(x => new { x.Category, x.TimestampUtc });
        });

        modelBuilder.Entity<ApplicationSetting>(e =>
        {
            e.ToTable("ApplicationSettings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Key).HasMaxLength(100).IsRequired();
            e.Property(x => x.Value).HasMaxLength(4000).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2");
            e.HasIndex(x => x.Key).IsUnique();
        });
    }
}
