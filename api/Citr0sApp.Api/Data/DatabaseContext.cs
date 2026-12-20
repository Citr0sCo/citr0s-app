using Citr0sApp.Api.Data.Records;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Citr0sApp.Api.Data;

public class DatabaseContext : DbContext
{
    public DatabaseContext()
    {
    }

    public DatabaseContext(DbContextOptions<DatabaseContext> options) : base(options)
    {
    }

    public DbSet<PlaytimeSnapshotRecord> PlaytimeSnapshots => Set<PlaytimeSnapshotRecord>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Tests pass their own (in-memory) connection; everything else uses the file on the assets volume.
        if (!optionsBuilder.IsConfigured)
        {
            Directory.CreateDirectory("assets");
            optionsBuilder.UseSqlite("Data Source=assets/citr0s-app.db");
        }

        // EF Core 11 throws on MigrationsNotFound; keep EF 10's log-and-continue behavior for contexts built without the migrations assembly.
        optionsBuilder.ConfigureWarnings(warnings => warnings.Log(RelationalEventId.MigrationsNotFound));
        
        var value = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        if (value == "Development")
        {
            optionsBuilder.EnableSensitiveDataLogging();
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PlaytimeSnapshotRecord>(entity =>
        {
            entity.ToTable("playtime_snapshots");
            entity.HasKey(snapshot => snapshot.Id);
            entity.Property(snapshot => snapshot.Platform).IsRequired().HasMaxLength(16);
            entity.Property(snapshot => snapshot.TitleId).IsRequired().HasMaxLength(64);
            entity.Property(snapshot => snapshot.Title).IsRequired();
            entity.HasIndex(snapshot => new { snapshot.Platform, snapshot.TitleId, snapshot.CapturedAt });
        });
    }
}