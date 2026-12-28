using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Citr0sApp.Api.Features.Activity;
using Citr0sApp.Api.Features.YearReview;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.YearReview;

[TestFixture]
public sealed class YearReviewsTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private SqliteConnection _connection = null!;
    private DatabaseContext _context = null!;
    private YearReviews _reviews = null!;

    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _context = new DatabaseContext(new DbContextOptionsBuilder<DatabaseContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _reviews = new YearReviews(_context, new YearReviewSettings(TimeZoneInfo.Utc));

        _context.GameTitles.Add(new GameTitleRecord { Platform = ActivityPlatform.Psn, TitleId = "PPSA1", Title = "GTA VI", Genres = "ACTION", FirstSeenAt = Now, LastSeenAt = Now });
        _context.PlaytimeHours.Add(new PlaytimeHourRecord { Platform = ActivityPlatform.Psn, TitleId = "PPSA1", HourStart = new DateTime(2026, 12, 19, 20, 0, 0, DateTimeKind.Utc), Minutes = 60 });
        _context.AchievementUnlocks.AddRange(
            Unlock("1", new DateTime(2025, 3, 1, 10, 0, 0, DateTimeKind.Utc)),
            Unlock("2", new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc)));
        _context.SaveChanges();
    }

    [TearDown]
    public void TearDown()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Test]
    public async Task ListsEveryYearWithDataNewestFirst()
    {
        Assert.That(await _reviews.GetYears(CancellationToken.None), Is.EqualTo(new[] { 2026, 2025 }));
    }

    [Test]
    public async Task BuildsAYearLiveUntilItIsSaved()
    {
        var review = (await _reviews.Get(2026, Now, CancellationToken.None))!;

        Assert.That(review.IsSaved, Is.False);
        Assert.That(review.IsPartial, Is.True);
        Assert.That(review.Playtime!.TotalMinutes, Is.EqualTo(60));
        Assert.That(review.Achievements!.Total, Is.EqualTo(1));
        Assert.That(await _reviews.Get(2024, Now, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task ComparesTheYearsGamesWithOtherPlayers()
    {
        _context.AchievementSyncs.Add(new AchievementSyncRecord
        {
            Platform = ActivityPlatform.Psn, TitleId = "NPWR1", TitleName = "GTA VI", Marker = "m", SyncedAt = Now,
            AchievementCount = 50, UnlockedCount = 10, AverageCompletion = 12
        });
        _context.GameTitles.Add(new GameTitleRecord
        {
            Platform = ActivityPlatform.Steam, TitleId = "20", Title = "Dirt Town", FirstSeenAt = Now, LastSeenAt = Now,
            CommunityAverageMinutes = 600, CommunityMedianMinutes = 240
        });
        _context.PlaytimeHours.Add(new PlaytimeHourRecord { Platform = ActivityPlatform.Steam, TitleId = "20", HourStart = new DateTime(2026, 12, 18, 20, 0, 0, DateTimeKind.Utc), Minutes = 30 });
        _context.PlaytimeSnapshots.AddRange(
            new PlaytimeSnapshotRecord { Platform = ActivityPlatform.Steam, TitleId = "20", Title = "Dirt Town", LifetimeMinutes = 700, CapturedAt = Now.AddDays(-2) },
            new PlaytimeSnapshotRecord { Platform = ActivityPlatform.Steam, TitleId = "20", Title = "Dirt Town", LifetimeMinutes = 730, CapturedAt = Now.AddDays(-1) },
            new PlaytimeSnapshotRecord { Platform = ActivityPlatform.Psn, TitleId = "PPSA1", Title = "GTA VI", LifetimeMinutes = 8755, CapturedAt = Now.AddDays(-1) },
            // Another platform's game with the same ID.
            new PlaytimeSnapshotRecord { Platform = ActivityPlatform.Xbox, TitleId = "20", Title = "Other", LifetimeMinutes = 9999, CapturedAt = Now.AddDays(-1) });
        await _context.SaveChangesAsync();

        var community = (await _reviews.Get(2026, Now, CancellationToken.None))!.Community!;

        Assert.That(community.Games.Select(game => (game.Title, game.Completion, game.AverageCompletion, game.LifetimeMinutes, game.AverageMinutes)), Is.EqualTo(new[]
        {
            ("GTA VI", (double?)20, (double?)12, (int?)8755, (int?)null),
            ("Dirt Town", null, null, 730, 600)
        }));
        Assert.That((community.CompletionAboveAverage, community.PlaytimeAboveAverage), Is.EqualTo((1, 1)));
    }

    [Test]
    public async Task SavesAYearBeforeItsUnlocksArePrunedAndServesTheSavedCopyAfterwards()
    {
        var newYear = new DateTime(2027, 1, 1, 0, 5, 0, DateTimeKind.Utc);

        var saved = await _reviews.SaveYearsBeforePruning(newYear - ActivityRetention.HourRetention, AchievementSync.HistoryStart(newYear), newYear, CancellationToken.None);
        await ActivityRetention.Prune(_context, newYear, CancellationToken.None);

        Assert.That(saved, Is.EqualTo(new[] { 2025 }));
        Assert.That(await _context.AchievementUnlocks.CountAsync(unlock => unlock.UnlockedAt.Year == 2025), Is.Zero);

        var review = (await _reviews.Get(2025, newYear, CancellationToken.None))!;
        Assert.That(review.IsSaved, Is.True);
        Assert.That(review.Achievements!.Total, Is.EqualTo(1));
        Assert.That(await _reviews.GetYears(CancellationToken.None), Is.EqualTo(new[] { 2026, 2025 }));

        Assert.That(await _reviews.SaveYearsBeforePruning(newYear - ActivityRetention.HourRetention, AchievementSync.HistoryStart(newYear), newYear, CancellationToken.None), Is.Empty,
            "A saved year is never saved again.");
    }

    [Test]
    public async Task ServesAYearKnownOnlyFromReportedPlays()
    {
        _context.GameTitles.Add(new GameTitleRecord { Platform = ActivityPlatform.Steam, TitleId = "20", Title = "Dirt Town", FirstSeenAt = Now, LastSeenAt = Now });
        _context.TitlePlayYears.Add(new TitlePlayYearRecord { Platform = ActivityPlatform.Steam, TitleId = "20", Year = 2024, LastPlayedAt = new DateTime(2024, 8, 1, 20, 0, 0, DateTimeKind.Utc) });
        await _context.SaveChangesAsync();

        Assert.That(await _reviews.GetYears(CancellationToken.None), Is.EqualTo(new[] { 2026, 2025, 2024 }));
        var review = (await _reviews.Get(2024, Now, CancellationToken.None))!;
        Assert.That(review.Playtime, Is.Null);
        Assert.That(review.Achievements, Is.Null);
        Assert.That(review.Games!.Games.Single().Title, Is.EqualTo("Dirt Town"));
    }

    [Test]
    public async Task SavesNothingWhileNoRowsAreDueForCleanup()
    {
        Assert.That(await _reviews.SaveYearsBeforePruning(Now - ActivityRetention.HourRetention, AchievementSync.HistoryStart(Now), Now, CancellationToken.None), Is.Empty);
    }

    private static AchievementUnlockRecord Unlock(string id, DateTime unlockedAt) => new()
    {
        Platform = ActivityPlatform.Psn,
        TitleId = "NPWR1",
        TitleName = "GTA VI",
        AchievementId = id,
        UnlockedAt = unlockedAt,
        RarityPercent = 10
    };
}
