using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Citr0sApp.Api.Features.Activity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
public sealed class RecentGamesTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private SqliteConnection _connection = null!;
    private DatabaseContext _context = null!;
    private ActivityFeedCache _cache = null!;
    private RecentGames _recentGames = null!;

    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _context = new DatabaseContext(new DbContextOptionsBuilder<DatabaseContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _cache = new ActivityFeedCache();
        _recentGames = new RecentGames(_context, _cache);
    }

    [TearDown]
    public void TearDown()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Test]
    public async Task AnswersNothingForAPlatformThatWasNeverPolled()
    {
        Assert.That(await _recentGames.Get(ActivityPlatform.Steam, CancellationToken.None), Is.Null);
    }

    [TestCase(540, 618, 1230, true, TestName = "Times that grow with the goal")]
    [TestCase(1800, 1660, 2120, true, TestName = "Times that differ by chance")]
    [TestCase(null, 6000, 6000, true, TestName = "No main story")]
    [TestCase(50235, 220654, 10820, false, TestName = "A main story longer than finishing everything")]
    [TestCase(360, 840, 180, false, TestName = "Extras longer than finishing everything")]
    [TestCase(1000, 500, null, false, TestName = "A main story longer than one with extras")]
    [TestCase(null, null, null, false, TestName = "No times")]
    public void LeavesOutTimesToBeatThatContradictEachOther(int? main, int? extras, int? completionist, bool kept)
    {
        var times = Citr0sApp.Api.Features.Activity.Types.TimeToBeat.From(new GameTitleRecord
        {
            TimeToBeatMainMinutes = main, TimeToBeatExtrasMinutes = extras, TimeToBeatCompletionistMinutes = completionist, TimeToBeatSubmissions = 4
        });

        Assert.That(times != null, Is.EqualTo(kept));
        if (kept)
            Assert.That((times!.MainMinutes, times.ExtrasMinutes, times.CompletionistMinutes, times.Submissions), Is.EqualTo((main, extras, completionist, 4)));
    }

    [Test]
    public async Task AddsAchievementProgressUnlocksGenresAndCommunityPlaytime()
    {
        _cache.Update(ActivityPlatform.Steam, new ActivityPollResult
        {
            Entries =
            {
                Entry(ActivityPlatform.Steam, "10", "Brotato", Now.AddDays(-3)),
                Entry(ActivityPlatform.Steam, "20", "Hades II", Now.AddHours(-2), lifetimeMinutes: 3000)
            }
        }, Now);
        _context.GameTitles.Add(new GameTitleRecord
        {
            Platform = ActivityPlatform.Steam, TitleId = "20", Title = "Hades II", ArtUrl = "https://example.com/hades.jpg",
            Genres = "ACTION|Role-playing (RPG)", CommunityAverageMinutes = 2563, CommunityMedianMinutes = 1280, FirstSeenAt = Now, LastSeenAt = Now
        });
        _context.AchievementSyncs.Add(Set(ActivityPlatform.Steam, "20", "Hades II", count: 50, unlocked: 20, average: 15.5));
        _context.AchievementUnlocks.AddRange(
            Unlock(ActivityPlatform.Steam, "20", "First", Now.AddDays(-10), rarity: 80),
            Unlock(ActivityPlatform.Steam, "20", "Second", Now.AddDays(-5), rarity: 2.5),
            Unlock(ActivityPlatform.Steam, "20", "Third", Now.AddDays(-2), rarity: 40),
            Unlock(ActivityPlatform.Steam, "20", "Fourth", Now.AddDays(-1), rarity: null),
            Unlock(ActivityPlatform.Steam, "99", "Other game", Now, rarity: 0.1));
        await _context.SaveChangesAsync();

        var response = (await _recentGames.Get(ActivityPlatform.Steam, CancellationToken.None))!;

        Assert.That(response.Platform, Is.EqualTo(ActivityPlatform.Steam));
        Assert.That(response.Status!.LastUpdatedAt, Is.EqualTo(Now));
        Assert.That(response.Games.Select(game => game.Title), Is.EqualTo(new[] { "Hades II", "Brotato" }));

        var hades = response.Games[0];
        Assert.That(hades.Genres, Is.EqualTo(new[] { "Action", "RPG" }));
        Assert.That(hades.ArtUrl, Is.EqualTo("https://example.com/hades.jpg"));
        Assert.That(hades.LifetimeMinutes, Is.EqualTo(3000));
        Assert.That(hades.Community!.AverageMinutes, Is.EqualTo(2563));
        Assert.That(hades.Community.MedianMinutes, Is.EqualTo(1280));

        var achievements = hades.Achievements!;
        Assert.That(achievements.Unlocked, Is.EqualTo(20));
        Assert.That(achievements.Total, Is.EqualTo(50));
        Assert.That(achievements.Completion, Is.EqualTo(40));
        Assert.That(achievements.AverageCompletion, Is.EqualTo(15.5));
        Assert.That(achievements.SyncedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(achievements.LatestUnlocks.Select(unlock => unlock.Name), Is.EqualTo(new[] { "Fourth", "Third", "Second" }));
        Assert.That(achievements.RarestUnlock!.Name, Is.EqualTo("Second"));
        Assert.That(achievements.RarestUnlock.RarityPercent, Is.EqualTo(2.5));

        var brotato = response.Games[1];
        Assert.That(brotato.Achievements, Is.Null);
        Assert.That(brotato.Community, Is.Null);
        Assert.That(brotato.Genres, Is.Empty);
    }

    [Test]
    public async Task MatchesPlayStationGamesToTheirTrophySetByName()
    {
        _cache.Update(ActivityPlatform.Psn, new ActivityPollResult
        {
            Entries = { Entry(ActivityPlatform.Psn, "PPSA1", "Grand Theft Auto® VI", Now) }
        }, Now);
        _context.AchievementSyncs.AddRange(
            Set(ActivityPlatform.Psn, "NPWR1", "Grand Theft Auto VI", count: 40, unlocked: 3, average: 10),
            Set(ActivityPlatform.Psn, "NPWR2", "grand theft auto VI", count: 40, unlocked: 12, average: 15));
        _context.AchievementUnlocks.Add(Unlock(ActivityPlatform.Psn, "NPWR2", "Welcome to Leonida", Now.AddHours(-1), rarity: 60, trophyType: "bronze"));
        await _context.SaveChangesAsync();

        var game = (await _recentGames.Get(ActivityPlatform.Psn, CancellationToken.None))!.Games.Single();

        Assert.That(game.Achievements!.Unlocked, Is.EqualTo(12));
        Assert.That(game.Achievements.Completion, Is.EqualTo(30));
        Assert.That(game.Achievements.AverageCompletion, Is.EqualTo(15));
        Assert.That(game.Achievements.LatestUnlocks.Single().TrophyType, Is.EqualTo("bronze"));
    }

    [Test]
    public void LeavesOutSetsThatWereNeverRead()
    {
        var entry = Entry(ActivityPlatform.Xbox, "1", "Forza", Now);

        var game = RecentGames.Build(new[] { entry }, Array.Empty<GameTitleRecord>(), Array.Empty<AchievementSyncRecord>(), Array.Empty<AchievementUnlockRecord>()).Single();

        Assert.That(game.Achievements, Is.Null);
        Assert.That(game.Title, Is.EqualTo("Forza"));
    }

    private static ActivityEntry Entry(string platform, string titleId, string title, DateTime lastPlayed, int? lifetimeMinutes = null) => new()
    {
        Platform = platform,
        TitleId = titleId,
        Title = title,
        LastPlayed = lastPlayed,
        LifetimeMinutes = lifetimeMinutes
    };

    private static AchievementSyncRecord Set(string platform, string titleId, string name, int count, int unlocked, double average) => new()
    {
        Platform = platform,
        TitleId = titleId,
        TitleName = name,
        Marker = "m",
        SyncedAt = Now,
        AchievementCount = count,
        UnlockedCount = unlocked,
        AverageCompletion = average
    };

    private static AchievementUnlockRecord Unlock(string platform, string titleId, string name, DateTime unlockedAt, double? rarity, string? trophyType = null) => new()
    {
        Platform = platform,
        TitleId = titleId,
        TitleName = titleId,
        AchievementId = name,
        Name = name,
        UnlockedAt = unlockedAt,
        RarityPercent = rarity,
        TrophyType = trophyType
    };
}
