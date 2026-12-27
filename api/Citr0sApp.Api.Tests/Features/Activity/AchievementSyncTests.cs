using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Citr0sApp.Api.Features.Activity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
public sealed class AchievementSyncTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private SqliteConnection _connection = null!;
    private DatabaseContext _context = null!;
    private FakeReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _context = new DatabaseContext(new DbContextOptionsBuilder<DatabaseContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _reader = new FakeReader();
    }

    [TearDown]
    public void TearDown()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Test]
    public async Task BackfillsNewestTitlesFirstWithinTheBudgetAndSkipsLongIdleOnes()
    {
        _reader.TitlesPerPoll = 2;
        var titles = new[]
        {
            Title("a", "1", Now.AddDays(-300)),
            Title("b", "1", Now.AddDays(-1)),
            Title("c", "1", Now.AddDays(-10)),
            Title("idle", "1", new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc))
        };

        await Sync(titles);
        Assert.That(_reader.Read, Is.EqualTo(new[] { "b", "c" }));

        await Sync(titles);
        Assert.That(_reader.Read, Is.EqualTo(new[] { "b", "c", "a" }));

        await Sync(titles);
        Assert.That(_reader.Read, Has.Count.EqualTo(3), "Nothing changed, so nothing is read again; the idle title is never read.");
    }

    [Test]
    public async Task ReadsATitleAgainWhenItsMarkerChangesAndRefreshesRarity()
    {
        _reader.Unlocks["a"] = new List<AchievementUnlock> { Unlock("x", Now.AddDays(-2), 30) };
        await Sync(Title("a", "1", Now));

        _reader.Unlocks["a"] = new List<AchievementUnlock> { Unlock("x", Now.AddDays(-2), 25), Unlock("y", Now.AddHours(-1), 4) };
        await Sync(Title("a", "2", Now));

        var unlocks = _context.AchievementUnlocks.AsNoTracking().OrderBy(unlock => unlock.AchievementId).ToList();
        Assert.That(unlocks.Select(unlock => (unlock.AchievementId, unlock.RarityPercent)), Is.EqualTo(new[] { ("x", (double?)25), ("y", 4) }));
        Assert.That(unlocks[0].TitleName, Is.EqualTo("Game a"));
        Assert.That(_reader.Read, Is.EqualTo(new[] { "a", "a" }));
    }

    [Test]
    public async Task KeepsTheSetSizeAndTheAveragePlayersCompletion()
    {
        // The owner's progress counts every unlock, including those from before the kept history.
        _reader.Sets["a"] = new AchievementSet
        {
            Unlocks = new List<AchievementUnlock> { Unlock("old", new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc), 50), Unlock("new", Now.AddDays(-1), 5) },
            Total = 40,
            Unlocked = 2,
            AverageCompletion = 12.5
        };
        await Sync(Title("a", "1", Now));

        var sync = _context.AchievementSyncs.AsNoTracking().Single();
        Assert.That((sync.TitleName, sync.AchievementCount, sync.UnlockedCount, sync.AverageCompletion), Is.EqualTo(("Game a", (int?)40, (int?)2, (double?)12.5)));
        Assert.That(_context.AchievementUnlocks.Select(unlock => unlock.AchievementId).ToList(), Is.EqualTo(new[] { "new" }));
    }

    [Test]
    public async Task LeavesTheComparisonEmptyWhenThePlatformDidNotListTheWholeSet()
    {
        _reader.Sets["a"] = new AchievementSet { Unlocked = 3, AverageCompletion = 20 };

        await Sync(Title("a", "1", Now));

        var sync = _context.AchievementSyncs.AsNoTracking().Single();
        Assert.That((sync.AchievementCount, sync.UnlockedCount, sync.AverageCompletion), Is.EqualTo(((int?)null, (int?)null, (double?)null)));
    }

    [Test]
    public async Task DropsUnlocksFromBeforeLastYear()
    {
        _reader.Unlocks["a"] = new List<AchievementUnlock>
        {
            Unlock("old", new DateTime(2024, 12, 31, 23, 0, 0, DateTimeKind.Utc), null),
            Unlock("kept", new DateTime(2025, 1, 1, 0, 30, 0, DateTimeKind.Utc), null)
        };

        await Sync(Title("a", "1", Now));

        Assert.That(_context.AchievementUnlocks.Select(unlock => unlock.AchievementId).ToList(), Is.EqualTo(new[] { "kept" }));
    }

    [Test]
    public async Task BacksOffAFailingTitleSoItCannotUseUpEveryPoll()
    {
        _reader.Failing.Add("bad");
        _reader.TitlesPerPoll = 1;

        await Sync(Title("bad", "1", Now), Title("good", "1", Now.AddDays(-1)));
        await Sync(Title("bad", "1", Now), Title("good", "1", Now.AddDays(-1)));

        Assert.That(_reader.Attempts, Is.EqualTo(new[] { "bad", "good" }));
        Assert.That(_context.AchievementSyncs.Single(sync => sync.TitleId == "bad").RetryAfter, Is.EqualTo(Now + AchievementSync.RetryAfterFailure));

        _reader.Failing.Clear();
        await AchievementSync.Sync(_context, ActivityPlatform.Xbox, _reader, new[] { Title("bad", "1", Now) }, Now.AddHours(7), NullLogger.Instance, CancellationToken.None);
        Assert.That(_reader.Read, Is.EqualTo(new[] { "good", "bad" }));
    }

    [Test]
    public async Task PrunesUnlocksFromBeforeLastYear()
    {
        _context.AchievementUnlocks.AddRange(
            new AchievementUnlockRecord { Platform = ActivityPlatform.Psn, TitleId = "t", TitleName = "T", AchievementId = "1", UnlockedAt = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc) },
            new AchievementUnlockRecord { Platform = ActivityPlatform.Psn, TitleId = "t", TitleName = "T", AchievementId = "2", UnlockedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc) });
        await _context.SaveChangesAsync();

        // On 1 January 2027 last year becomes 2026, so 2025's unlocks go.
        var pruned = await ActivityRetention.Prune(_context, new DateTime(2027, 1, 1, 0, 10, 0, DateTimeKind.Utc), CancellationToken.None);

        Assert.That(pruned.Unlocks, Is.EqualTo(1));
        Assert.That(_context.AchievementUnlocks.AsNoTracking().Select(unlock => unlock.AchievementId).ToList(), Is.EqualTo(new[] { "2" }));
    }

    private Task Sync(params AchievementTitle[] titles) =>
        AchievementSync.Sync(_context, ActivityPlatform.Xbox, _reader, titles, Now, NullLogger.Instance, CancellationToken.None);

    private static AchievementTitle Title(string id, string marker, DateTime lastActivity) => new()
    {
        TitleId = id,
        TitleName = "Game " + id,
        Marker = marker,
        LastActivityAt = lastActivity
    };

    private static AchievementUnlock Unlock(string id, DateTime unlockedAt, double? rarity) => new()
    {
        AchievementId = id,
        Name = "Achievement " + id,
        UnlockedAt = unlockedAt,
        RarityPercent = rarity
    };

    private sealed class FakeReader : IAchievementReader
    {
        public int TitlesPerPoll { get; set; } = 10;
        public Dictionary<string, List<AchievementUnlock>> Unlocks { get; } = new();
        public Dictionary<string, AchievementSet> Sets { get; } = new();
        public HashSet<string> Failing { get; } = new();
        public List<string> Attempts { get; } = new();
        public List<string> Read { get; } = new();

        public Task<AchievementSet> GetAchievements(AchievementTitle title, CancellationToken cancellationToken)
        {
            Attempts.Add(title.TitleId);
            if (Failing.Contains(title.TitleId))
                throw new HttpRequestException("down");

            Read.Add(title.TitleId);
            if (Sets.TryGetValue(title.TitleId, out var set))
                return Task.FromResult(set);
            return Task.FromResult(new AchievementSet { Unlocks = Unlocks.TryGetValue(title.TitleId, out var unlocks) ? unlocks : new List<AchievementUnlock>() });
        }
    }
}
