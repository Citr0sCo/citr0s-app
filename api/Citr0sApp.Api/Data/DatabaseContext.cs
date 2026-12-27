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
    public DbSet<PlaytimeHourRecord> PlaytimeHours => Set<PlaytimeHourRecord>();
    public DbSet<GameTitleRecord> GameTitles => Set<GameTitleRecord>();
    public DbSet<AchievementUnlockRecord> AchievementUnlocks => Set<AchievementUnlockRecord>();
    public DbSet<AchievementSyncRecord> AchievementSyncs => Set<AchievementSyncRecord>();
    public DbSet<YearReviewRecord> YearReviews => Set<YearReviewRecord>();
    public DbSet<TitlePlayYearRecord> TitlePlayYears => Set<TitlePlayYearRecord>();
    public DbSet<PlatformProfileRecord> PlatformProfiles => Set<PlatformProfileRecord>();
    public DbSet<SourceSnapshotRecord> SourceSnapshots => Set<SourceSnapshotRecord>();
    public DbSet<NintendoPlayDayRecord> NintendoPlayDays => Set<NintendoPlayDayRecord>();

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

        modelBuilder.Entity<PlaytimeHourRecord>(entity =>
        {
            entity.ToTable("playtime_hours");
            entity.HasKey(hour => hour.Id);
            entity.Property(hour => hour.Platform).IsRequired().HasMaxLength(16);
            entity.Property(hour => hour.TitleId).IsRequired().HasMaxLength(64);
            entity.HasIndex(hour => new { hour.Platform, hour.TitleId, hour.HourStart }).IsUnique();
            entity.HasIndex(hour => hour.HourStart);
        });

        modelBuilder.Entity<GameTitleRecord>(entity =>
        {
            entity.ToTable("game_titles");
            entity.HasKey(title => new { title.Platform, title.TitleId });
            entity.Property(title => title.Platform).HasMaxLength(16);
            entity.Property(title => title.TitleId).HasMaxLength(64);
            entity.Property(title => title.Title).IsRequired();
        });

        modelBuilder.Entity<AchievementUnlockRecord>(entity =>
        {
            entity.ToTable("achievement_unlocks");
            entity.HasKey(unlock => unlock.Id);
            entity.Property(unlock => unlock.Platform).IsRequired().HasMaxLength(16);
            entity.Property(unlock => unlock.TitleId).IsRequired().HasMaxLength(64);
            entity.Property(unlock => unlock.AchievementId).IsRequired().HasMaxLength(128);
            entity.Property(unlock => unlock.TitleName).IsRequired();
            entity.HasIndex(unlock => new { unlock.Platform, unlock.TitleId, unlock.AchievementId }).IsUnique();
            entity.HasIndex(unlock => unlock.UnlockedAt);
        });

        modelBuilder.Entity<AchievementSyncRecord>(entity =>
        {
            entity.ToTable("achievement_syncs");
            entity.HasKey(sync => new { sync.Platform, sync.TitleId });
            entity.Property(sync => sync.Platform).HasMaxLength(16);
            entity.Property(sync => sync.TitleId).HasMaxLength(64);
            entity.Property(sync => sync.Marker).IsRequired();
        });

        modelBuilder.Entity<YearReviewRecord>(entity =>
        {
            entity.ToTable("year_reviews");
            entity.HasKey(review => review.Year);
            entity.Property(review => review.Year).ValueGeneratedNever();
            entity.Property(review => review.Json).IsRequired();
        });

        modelBuilder.Entity<TitlePlayYearRecord>(entity =>
        {
            entity.ToTable("title_play_years");
            entity.HasKey(row => new { row.Platform, row.TitleId, row.Year });
            entity.Property(row => row.Platform).HasMaxLength(16);
            entity.Property(row => row.TitleId).HasMaxLength(64);
            entity.HasIndex(row => row.Year);
        });

        modelBuilder.Entity<PlatformProfileRecord>(entity =>
        {
            entity.ToTable("platform_profiles");
            entity.HasKey(profile => profile.Platform);
            entity.Property(profile => profile.Platform).HasMaxLength(16);
            entity.Property(profile => profile.Name).IsRequired();
            entity.Property(profile => profile.Url).IsRequired();
        });

        modelBuilder.Entity<SourceSnapshotRecord>(entity =>
        {
            entity.ToTable("source_snapshots");
            entity.HasKey(snapshot => snapshot.Key);
            entity.Property(snapshot => snapshot.Key).HasMaxLength(128);
            entity.Property(snapshot => snapshot.Json).IsRequired();
        });

        modelBuilder.Entity<NintendoPlayDayRecord>(entity =>
        {
            entity.ToTable("nintendo_play_days");
            entity.HasKey(day => new { day.TitleId, day.Date });
            entity.Property(day => day.TitleId).HasMaxLength(64);
            entity.Property(day => day.Title).IsRequired();
        });
    }
}