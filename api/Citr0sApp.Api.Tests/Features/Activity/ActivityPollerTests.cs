using System.Net;
using System.Text;
using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Citr0sApp.Api.Features.Activity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
public sealed class ActivityPollerTests
{
    private SqliteConnection _connection = null!;
    private ServiceProvider _services = null!;
    private ManualTimeProvider _time = null!;
    private StoreStub _stores = null!;

    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _services = new ServiceCollection()
            .AddDbContext<DatabaseContext>(options => options.UseSqlite(_connection))
            .BuildServiceProvider();

        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<DatabaseContext>().Database.EnsureCreated();

        _time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        _stores = new StoreStub();
    }

    [TearDown]
    public void TearDown()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    [Test]
    public async Task ServesTheLastGoodEntriesWhenAProviderStartsFailing()
    {
        var provider = new FakeProvider(ActivityPlatform.Steam, () => new List<ActivityEntry> { Entry(ActivityPlatform.Steam, "1", 600, 60) });
        var cache = new ActivityFeedCache();
        var poller = CreatePoller(cache, provider);

        await poller.PollOnce(CancellationToken.None);
        provider.Next = () => throw new HttpRequestException("down");
        await poller.PollOnce(CancellationToken.None);

        var feed = cache.GetFeed();
        Assert.That(feed.Entries.Select(entry => entry.TitleId), Is.EqualTo(new[] { "1" }));
        Assert.That(feed.Platforms.Single().IsStale, Is.True);
    }

    [Test]
    public async Task SkipsProvidersThatAreNotConfigured()
    {
        var provider = new FakeProvider(ActivityPlatform.Xbox, () => throw new InvalidOperationException("should not be called")) { Configured = false };
        var cache = new ActivityFeedCache();

        await CreatePoller(cache, provider).PollOnce(CancellationToken.None);

        Assert.That(cache.GetFeed().Platforms, Is.Empty);
    }

    [Test]
    public async Task RecordsSnapshotsOnlyWhenPlaytimeChanges()
    {
        var lifetime = 600;
        var provider = new FakeProvider(ActivityPlatform.Steam, () => new List<ActivityEntry> { Entry(ActivityPlatform.Steam, "1", lifetime, 60) });
        var poller = CreatePoller(new ActivityFeedCache(), provider);

        await poller.PollOnce(CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(10));
        await poller.PollOnce(CancellationToken.None);
        lifetime = 640;
        _time.Advance(TimeSpan.FromMinutes(10));
        await poller.PollOnce(CancellationToken.None);

        using var scope = _services.CreateScope();
        var lifetimes = scope.ServiceProvider.GetRequiredService<DatabaseContext>().PlaytimeSnapshots
            .OrderBy(snapshot => snapshot.CapturedAt)
            .Select(snapshot => snapshot.LifetimeMinutes)
            .ToList();
        Assert.That(lifetimes, Is.EqualTo(new int?[] { 600, 640 }));
    }

    [Test]
    public async Task DerivesRecentMinutesForPlatformsThatOnlyReportLifetime()
    {
        var lifetime = 1000;
        var provider = new FakeProvider(ActivityPlatform.Psn, () => new List<ActivityEntry> { Entry(ActivityPlatform.Psn, "ppsa1", lifetime, null) });
        var cache = new ActivityFeedCache();
        var poller = CreatePoller(cache, provider);

        await poller.PollOnce(CancellationToken.None);
        lifetime = 1090;
        _time.Advance(TimeSpan.FromDays(1));
        await poller.PollOnce(CancellationToken.None);

        var entry = cache.GetFeed().Entries.Single();
        Assert.That(entry.RecentMinutes, Is.EqualTo(90));
        Assert.That(entry.RecentIsPartial, Is.True);
    }

    [Test]
    public async Task LeavesFeedGamesOlderThanTwoWeeksWithoutRecentPlaytime()
    {
        var recent = Entry(ActivityPlatform.Psn, "ppsa1", 1000, null);
        var old = Entry(ActivityPlatform.Psn, "ppsa2", 500, null, new DateTime(2026, 10, 1, 20, 0, 0, DateTimeKind.Utc));
        var provider = new FakeProvider(ActivityPlatform.Psn, () => new List<ActivityEntry> { recent, old });
        var cache = new ActivityFeedCache();

        await CreatePoller(cache, provider).PollOnce(CancellationToken.None);

        Assert.That(cache.GetFeed().Entries.Select(entry => entry.TitleId), Is.EqualTo(new[] { "ppsa1", "ppsa2" }));
        Assert.That(cache.GetFeed().Entries[1].RecentMinutes, Is.Null);
        Assert.That(Query(context => context.PlaytimeSnapshots.Select(snapshot => snapshot.TitleId).ToList()), Is.EqualTo(new[] { "ppsa1" }));
    }

    [Test]
    public async Task RestoresTheLastKnownProfileAndGamerscoreAfterARestart()
    {
        var provider = new FakeProvider(ActivityPlatform.Xbox, () => new List<ActivityEntry> { Entry(ActivityPlatform.Xbox, "1", 60, null) })
        {
            Profile = () => new PlatformProfile { Name = "Citr0s", Url = "https://www.xbox.com/en-US/play/user/Citr0s", AvatarUrl = "https://example.com/pic.png", Status = PresenceStatus.Online },
            Library = () => new PlatformLibrary { PlayedCount = 10, Gamerscore = 45120 }
        };
        await CreatePoller(new ActivityFeedCache(), provider).PollOnce(CancellationToken.None);

        // A new cache is a restart; Xbox Live now throttles the account lookup.
        provider.Profile = () => null;
        provider.Library = () => new PlatformLibrary { PlayedCount = 11, Gamerscore = null };
        var cache = new ActivityFeedCache();
        await CreatePoller(cache, provider).PollOnce(CancellationToken.None);

        var status = cache.GetFeed().Platforms.Single();
        Assert.That(status.Profile!.Name, Is.EqualTo("Citr0s"));
        Assert.That(status.Profile.Url, Is.EqualTo("https://www.xbox.com/en-US/play/user/Citr0s"));
        Assert.That(status.Profile.AvatarUrl, Is.EqualTo("https://example.com/pic.png"));
        Assert.That(status.Profile.Status, Is.Null);
        Assert.That(status.Profile.LastOnline, Is.EqualTo(new DateTime(2026, 12, 19, 21, 0, 0, DateTimeKind.Utc)));
        Assert.That(status.Library!.PlayedCount, Is.EqualTo(11));
        Assert.That(status.Library.Gamerscore, Is.EqualTo(45120));
    }

    [Test]
    public async Task KeepsTheSavedProfileCurrent()
    {
        var name = "Citr0s";
        var gamerscore = (int?)100;
        var provider = new FakeProvider(ActivityPlatform.Xbox, () => new List<ActivityEntry>())
        {
            Profile = () => new PlatformProfile { Name = name, Url = "https://example.com/" + name },
            Library = () => new PlatformLibrary { Gamerscore = gamerscore }
        };
        var poller = CreatePoller(new ActivityFeedCache(), provider);

        await poller.PollOnce(CancellationToken.None);
        name = "Citr0s2";
        gamerscore = null;
        await poller.PollOnce(CancellationToken.None);

        var saved = Query(context => context.PlatformProfiles.Single());
        Assert.That(saved.Name, Is.EqualTo("Citr0s2"));
        Assert.That(saved.Url, Is.EqualTo("https://example.com/Citr0s2"));
        Assert.That(saved.Gamerscore, Is.EqualTo(100));
    }

    [Test]
    public async Task LeavesTheProfileEmptyWhenNoneWasEverRead()
    {
        var provider = new FakeProvider(ActivityPlatform.Psn, () => new List<ActivityEntry> { Entry(ActivityPlatform.Psn, "1", 60, null) });
        var cache = new ActivityFeedCache();

        await CreatePoller(cache, provider).PollOnce(CancellationToken.None);

        Assert.That(cache.GetFeed().Platforms.Single().Profile, Is.Null);
        Assert.That(Query(context => context.PlatformProfiles.Count()), Is.EqualTo(0));
    }

    [Test]
    public async Task RecordsHourlyPlaytimeFromTheMinutesGainedBetweenPolls()
    {
        var lifetime = 600;
        var lastPlayed = new DateTime(2026, 12, 20, 11, 0, 0, DateTimeKind.Utc);
        var provider = new FakeProvider(ActivityPlatform.Psn, () => new List<ActivityEntry> { Entry(ActivityPlatform.Psn, "ppsa1", lifetime, null, lastPlayed) });
        var poller = CreatePoller(new ActivityFeedCache(), provider);

        await poller.PollOnce(CancellationToken.None);
        _time.Advance(TimeSpan.FromHours(3));
        lifetime = 690;
        lastPlayed = new DateTime(2026, 12, 20, 14, 30, 0, DateTimeKind.Utc);
        await poller.PollOnce(CancellationToken.None);

        var hours = Query(context => context.PlaytimeHours.OrderBy(hour => hour.HourStart).ToList());
        Assert.That(hours.Select(hour => (hour.HourStart.Hour, hour.Minutes)), Is.EqualTo(new[] { (13, 60.0), (14, 30.0) }));
    }

    [Test]
    public async Task CountsATrackedTotalFromNothingSoItsFirstMinutesReachTheHours()
    {
        // Nintendo's total is what the dashboard recorded, so even its first poll's minutes were played.
        var total = 5;
        var lastPlayed = new DateTime(2026, 12, 20, 11, 14, 0, DateTimeKind.Utc);
        var provider = new FakeProvider(ActivityPlatform.Nintendo, () => new List<ActivityEntry> { Tracked(total, lastPlayed) });
        var poller = CreatePoller(new ActivityFeedCache(), provider);

        await poller.PollOnce(CancellationToken.None);
        Assert.That(Query(context => context.PlaytimeHours.Select(hour => new { hour.HourStart, hour.Minutes }).ToList().Select(hour => (hour.HourStart.Hour, hour.Minutes))),
            Is.EqualTo(new[] { (11, 5.0) }), "ends at the last-played time");

        _time.Advance(TimeSpan.FromMinutes(15));
        await poller.PollOnce(CancellationToken.None);
        Assert.That(Query(context => context.PlaytimeHours.Sum(hour => hour.Minutes)), Is.EqualTo(5.0), "nothing new, nothing added");

        _time.Advance(TimeSpan.FromHours(2));
        total = 50;
        lastPlayed = new DateTime(2026, 12, 20, 13, 30, 0, DateTimeKind.Utc);
        await poller.PollOnce(CancellationToken.None);
        var hours = Query(context => context.PlaytimeHours.OrderBy(hour => hour.HourStart).ToList());
        Assert.That(hours.Select(hour => (hour.HourStart.Hour, hour.Minutes)), Is.EqualTo(new[] { (11, 5.0), (12, 15.0), (13, 30.0) }));
    }

    [Test]
    public async Task FillsInATrackedTotalThatOnlyABaselineSnapshotHeld()
    {
        // A total first recorded before tracked totals counted: its snapshot holds 5 minutes, the hours none.
        using (var scope = _services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            context.PlaytimeSnapshots.Add(new PlaytimeSnapshotRecord
            {
                Platform = ActivityPlatform.Nintendo, TitleId = "zelda", Title = "Zelda", LifetimeMinutes = 5,
                LastPlayedAt = new DateTime(2026, 12, 20, 10, 53, 0, DateTimeKind.Utc), CapturedAt = new DateTime(2026, 12, 20, 10, 53, 0, DateTimeKind.Utc)
            });
            await context.SaveChangesAsync();
        }
        var provider = new FakeProvider(ActivityPlatform.Nintendo, () => new List<ActivityEntry> { Tracked(5, new DateTime(2026, 12, 20, 10, 53, 0, DateTimeKind.Utc)) });

        await CreatePoller(new ActivityFeedCache(), provider).PollOnce(CancellationToken.None);

        Assert.That(Query(context => context.PlaytimeHours.Sum(hour => hour.Minutes)), Is.EqualTo(5.0));
        Assert.That(Query(context => context.PlaytimeSnapshots.Count()), Is.EqualTo(1), "the unchanged total needs no new snapshot");
    }

    private static ActivityEntry Tracked(int total, DateTime lastPlayed) => new()
    {
        Platform = ActivityPlatform.Nintendo,
        TitleId = "zelda",
        Title = "Zelda",
        LastPlayed = lastPlayed,
        RecentMinutes = total,
        LifetimeMinutes = total,
        LifetimeIsTracked = true
    };

    [TestCase(ActivityPlatform.Steam)]
    [TestCase(ActivityPlatform.Psn)]
    [TestCase(ActivityPlatform.Xbox)]
    public async Task CountsMinutesGainedAcrossPollsWithoutATotal(string platform)
    {
        await PollTotals(platform, 100, null, null, 160, 170);

        Assert.That(RecordedMinutes("1"), Is.EqualTo(70).Within(0.01));
    }

    [TestCase(ActivityPlatform.Steam)]
    [TestCase(ActivityPlatform.Psn)]
    [TestCase(ActivityPlatform.Xbox)]
    public async Task DoesNotCountATotalAgainAfterItBrieflyDrops(string platform)
    {
        await PollTotals(platform, 5000, 0, 5000, 5010);

        Assert.That(RecordedMinutes("1"), Is.EqualTo(10).Within(0.01));
    }

    [TestCase(ActivityPlatform.Steam)]
    [TestCase(ActivityPlatform.Psn)]
    [TestCase(ActivityPlatform.Xbox)]
    public async Task CountsANewGamesFirstMinutes(string platform)
    {
        // Another game was there from the first poll; the new one first appears without a total.
        int?[] totals = { null, 7, null, 43 };
        var poll = -1;
        var other = Entry(platform, "other", 900, null);
        var provider = new FakeProvider(platform, () => poll < 0 ? new() { other } : new() { other, Entry(platform, "new", totals[poll], null, new DateTime(2026, 12, 20, 12, 5, 0, DateTimeKind.Utc)) });
        var cache = new ActivityFeedCache();
        var poller = CreatePoller(cache, provider);
        for (; poll < totals.Length; poll++, _time.Advance(TimeSpan.FromMinutes(10)))
            await poller.PollOnce(CancellationToken.None);

        Assert.That(RecordedMinutes("new"), Is.EqualTo(43).Within(0.01));
        Assert.That(RecordedMinutes("other"), Is.Zero, "a game there from the start only has a starting point");
        Assert.That(cache.GetFeed().Entries.Single(entry => entry.TitleId == "new").RecentMinutes, Is.EqualTo(43));
    }

    [Test]
    public async Task DoesNotCountTheYearsOfAnOldGameThatTurnsUpAgain()
    {
        var listed = new List<ActivityEntry> { Entry(ActivityPlatform.Psn, "other", 900, null) };
        var poller = CreatePoller(new ActivityFeedCache(), new FakeProvider(ActivityPlatform.Psn, () => listed));
        await poller.PollOnce(CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(10));
        listed.Add(Entry(ActivityPlatform.Psn, "old", 12000, null, _time.GetUtcNow().UtcDateTime));
        await poller.PollOnce(CancellationToken.None);

        Assert.That(RecordedMinutes("old"), Is.Zero);
    }

    [TestCase(ActivityPlatform.Steam)]
    [TestCase(ActivityPlatform.Psn)]
    [TestCase(ActivityPlatform.Xbox)]
    public async Task CountsTheWholeFirstSessionBackInAnOldGame(string platform)
    {
        var old = Entry(platform, "old", 600, null, new DateTime(2023, 5, 1, 20, 0, 0, DateTimeKind.Utc));
        var played = new List<ActivityEntry> { Entry(platform, "other", 900, null) };
        var provider = new FakeProvider(platform, () => played) { KnownTotals = () => new() { old } };
        var poller = CreatePoller(new ActivityFeedCache(), provider);
        await poller.PollOnce(CancellationToken.None);

        // Reported in one go when the session ends, as PSN does.
        _time.Advance(TimeSpan.FromHours(4));
        old = Entry(platform, "old", 780, null, _time.GetUtcNow().UtcDateTime);
        played.Add(old);
        await poller.PollOnce(CancellationToken.None);

        Assert.That(RecordedMinutes("old"), Is.EqualTo(180).Within(0.01));
    }

    [Test]
    public async Task RestoresPlaytimeLostByEarlierVersionsOnce()
    {
        // Halo as it was recorded: 7 minutes as a starting point, a poll without a total, then 43.
        var played = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        Query(context =>
        {
            context.GameTitles.AddRange(
                new GameTitleRecord { Platform = ActivityPlatform.Xbox, TitleId = "other", Title = "Other", FirstSeenAt = played.AddDays(-8), LastSeenAt = played.AddDays(-8) },
                new GameTitleRecord { Platform = ActivityPlatform.Xbox, TitleId = "halo", Title = "Halo", FirstSeenAt = played.AddMinutes(10), LastSeenAt = played.AddMinutes(40) });
            foreach (var (id, total, minute) in new (string, int?, int)[] { ("halo", 7, 10), ("halo", null, 20), ("halo", 43, 40), ("other", 900, -11520), ("other", 910, -11500) })
                context.PlaytimeSnapshots.Add(new PlaytimeSnapshotRecord { Platform = ActivityPlatform.Xbox, TitleId = id, Title = id, LifetimeMinutes = total, LastPlayedAt = played.AddMinutes(Math.Min(minute, 0)), CapturedAt = played.AddMinutes(minute) });
            context.PlaytimeHours.Add(new PlaytimeHourRecord { Platform = ActivityPlatform.Xbox, TitleId = "other", HourStart = played.AddDays(-8), Minutes = 10 });
            return context.SaveChanges();
        });

        await CreatePoller(new ActivityFeedCache()).PollOnce(CancellationToken.None);
        await CreatePoller(new ActivityFeedCache()).PollOnce(CancellationToken.None);

        Assert.That(RecordedMinutes("halo"), Is.EqualTo(43).Within(0.01), "restored once, not on every start");
        Assert.That(RecordedMinutes("other"), Is.EqualTo(10).Within(0.01), "nothing was missing");
        Assert.That(Query(context => context.PlaytimeHours.Where(hour => hour.TitleId == "halo").Select(hour => hour.HourStart).ToList()).Distinct(),
            Is.EquivalentTo(new[] { played.AddHours(-1), played }));
    }

    [Test]
    public async Task KeepsTheLastKnownTotalWhenPruningAroundAMissingOne()
    {
        var now = _time.GetUtcNow().UtcDateTime;
        Query(context =>
        {
            var missing = Snapshot("1", 0, now.AddDays(-40));
            missing.LifetimeMinutes = null;
            context.PlaytimeSnapshots.AddRange(Snapshot("1", 500, now.AddDays(-50)), missing);
            return context.SaveChanges();
        });

        await CreatePoller(new ActivityFeedCache()).PollOnce(CancellationToken.None);

        Assert.That(Query(context => context.PlaytimeSnapshots.Any(snapshot => snapshot.LifetimeMinutes == 500)), Is.True);
    }

    /// <summary>Polls one game every ten minutes, with these lifetime totals in turn.</summary>
    private async Task PollTotals(string platform, params int?[] totals)
    {
        int? total = null;
        var poller = CreatePoller(new ActivityFeedCache(), new FakeProvider(platform, () => new() { Entry(platform, "1", total, null, _time.GetUtcNow().UtcDateTime) }));
        foreach (var next in totals)
        {
            total = next;
            await poller.PollOnce(CancellationToken.None);
            _time.Advance(TimeSpan.FromMinutes(10));
        }
    }

    private double RecordedMinutes(string titleId) =>
        Query(context => context.PlaytimeHours.Where(hour => hour.TitleId == titleId).ToList()).Sum(hour => hour.Minutes);

    [Test]
    public async Task RecordsEveryPlayedTitleNotJustTheFeed()
    {
        var feed = Entry(ActivityPlatform.Steam, "1", 600, 60);
        var older = Entry(ActivityPlatform.Steam, "2", 300, 30);
        var provider = new FakeProvider(ActivityPlatform.Steam, () => new List<ActivityEntry> { feed }) { Played = () => new List<ActivityEntry> { feed, older } };
        var cache = new ActivityFeedCache();

        await CreatePoller(cache, provider).PollOnce(CancellationToken.None);

        Assert.That(cache.GetFeed().Entries.Select(entry => entry.TitleId), Is.EqualTo(new[] { "1" }));
        Assert.That(Query(context => context.PlaytimeSnapshots.Select(snapshot => snapshot.TitleId).OrderBy(id => id).ToList()), Is.EqualTo(new[] { "1", "2" }));
        Assert.That(Query(context => context.GameTitles.Select(title => title.TitleId).OrderBy(id => id).ToList()), Is.EqualTo(new[] { "1", "2" }));
    }

    [Test]
    public async Task NotesTheYearEachTitleWasLastPlayedInWithItsArtwork()
    {
        var thisYear = Entry(ActivityPlatform.Psn, "ppsa1", 100, null, new DateTime(2026, 6, 1, 20, 0, 0, DateTimeKind.Utc));
        thisYear.ArtUrl = "https://image.api.playstation.com/hero.jpg";
        thisYear.Genres = new List<string> { "ACTION" };
        var lastYear = Entry(ActivityPlatform.Psn, "ppsa2", 100, null, new DateTime(2025, 11, 2, 20, 0, 0, DateTimeKind.Utc));
        var titles = new List<ActivityEntry> { thisYear, lastYear };
        var poller = CreatePoller(new ActivityFeedCache(), new FakeProvider(ActivityPlatform.Psn, () => new List<ActivityEntry>()) { Titles = () => titles });

        await poller.PollOnce(CancellationToken.None);
        var later = Entry(ActivityPlatform.Psn, "ppsa1", 100, null, new DateTime(2026, 12, 19, 20, 0, 0, DateTimeKind.Utc));
        titles = new List<ActivityEntry> { later, lastYear };
        _time.Advance(TimeSpan.FromMinutes(15));
        await poller.PollOnce(CancellationToken.None);

        var rows = Query(context => context.TitlePlayYears.OrderBy(row => row.TitleId).ToList());
        Assert.That(rows.Select(row => (row.TitleId, row.Year)), Is.EqualTo(new[] { ("ppsa1", 2026), ("ppsa2", 2025) }));
        Assert.That(DateTime.SpecifyKind(rows[0].LastPlayedAt, DateTimeKind.Utc), Is.EqualTo(new DateTime(2026, 12, 19, 20, 0, 0, DateTimeKind.Utc)));

        var title = Query(context => context.GameTitles.Single(game => game.TitleId == "ppsa1"));
        Assert.That(title.ArtUrl, Is.EqualTo("https://image.api.playstation.com/hero.jpg"), "A poll without artwork keeps the artwork already found.");
        Assert.That(title.Genres, Is.EqualTo("ACTION"));
    }

    [Test]
    public async Task LooksUpHowLongSteamOwnersPlayEachPlayedSteamGameMonthly()
    {
        _stores.SteamSpy = """{"appid":20,"name":"Dirt","average_forever":600,"median_forever":240}""";
        var poller = CreatePoller(new ActivityFeedCache(),
            new FakeProvider(ActivityPlatform.Steam, () => new List<ActivityEntry>()) { Titles = () => new List<ActivityEntry> { Entry(ActivityPlatform.Steam, "20", 70, 10) } });

        await poller.PollOnce(CancellationToken.None);
        await poller.PollOnce(CancellationToken.None);

        var title = Query(context => context.GameTitles.Single());
        Assert.That((title.CommunityAverageMinutes, title.CommunityMedianMinutes), Is.EqualTo(((int?)600, (int?)240)));
        Assert.That(_stores.Requests.Count(url => url.Contains("steamspy.com", StringComparison.Ordinal)), Is.EqualTo(1), "Looked up once a month.");
        Assert.That(_stores.Requests.Single(url => url.Contains("steamspy.com", StringComparison.Ordinal)), Does.EndWith("api.php?request=appdetails&appid=20"));
    }

    [Test]
    public async Task KeepsSteamSpyZerosAsUnknownAndRetriesAFailedLookupTheNextDay()
    {
        _stores.SteamSpy = """{"appid":20,"average_forever":0,"median_forever":0}""";
        await CreatePoller(new ActivityFeedCache(),
            new FakeProvider(ActivityPlatform.Steam, () => new List<ActivityEntry>()) { Titles = () => new List<ActivityEntry> { Entry(ActivityPlatform.Steam, "20", 70, 10) } }).PollOnce(CancellationToken.None);
        var now = _time.GetUtcNow().UtcDateTime;

        var title = Query(context => context.GameTitles.Single());
        Assert.That((title.CommunityAverageMinutes, title.CommunityMedianMinutes), Is.EqualTo(((int?)null, (int?)null)));
        Assert.That(title.CommunityCheckedAt, Is.EqualTo(now));

        _stores.SteamSpy = null;
        Query(context =>
        {
            context.GameTitles.Single().CommunityCheckedAt = null;
            return context.SaveChanges();
        });
        await CreatePoller(new ActivityFeedCache()).PollOnce(CancellationToken.None);

        title = Query(context => context.GameTitles.Single());
        Assert.That(title.CommunityCheckedAt, Is.EqualTo(now - CommunityPlaytimeLookup.RefreshAfter + CommunityPlaytimeLookup.RetryAfterFailure));
    }

    [Test]
    public async Task LooksUpXboxArtworkWithTheGenres()
    {
        _stores.Xbox = """
            {"Products":[{"LocalizedProperties":[{"Images":[
              {"ImagePurpose":"BoxArt","Uri":"//store-images.s-microsoft.com/image/apps.box"},
              {"ImagePurpose":"TitledHeroArt","Uri":"//store-images.s-microsoft.com/image/apps.hero"}]}],
              "Properties":{"Categories":["Shooter"]}}]}
            """;

        await CreatePoller(new ActivityFeedCache(),
            new FakeProvider(ActivityPlatform.Xbox, () => new List<ActivityEntry> { Entry(ActivityPlatform.Xbox, "1234", 70, null) })).PollOnce(CancellationToken.None);

        var title = Query(context => context.GameTitles.Single());
        Assert.That(title.ArtUrl, Is.EqualTo("https://store-images.s-microsoft.com/image/apps.hero?w=960"));
        Assert.That(title.Genres, Is.EqualTo("Shooter"));
    }

    [Test]
    public async Task LooksUpAnXboxTitleWithGenresButNoArtwork()
    {
        Query(context =>
        {
            var now = _time.GetUtcNow().UtcDateTime;
            context.GameTitles.Add(new GameTitleRecord { Platform = ActivityPlatform.Xbox, TitleId = "1234", Title = "Halo", Genres = "Shooter", FirstSeenAt = now, LastSeenAt = now });
            context.GameTitles.Add(new GameTitleRecord { Platform = ActivityPlatform.Steam, TitleId = "20", Title = "Dirt", Genres = "Racing", FirstSeenAt = now, LastSeenAt = now });
            context.SaveChanges();
            return 0;
        });
        _stores.Xbox = """{"Products":[{"LocalizedProperties":[{"Images":[{"ImagePurpose":"SuperHeroArt","Uri":"https://store-images.s-microsoft.com/image/apps.super"}]}],"Properties":{}}]}""";

        await CreatePoller(new ActivityFeedCache()).PollOnce(CancellationToken.None);

        Assert.That(_stores.Requests, Has.Count.EqualTo(1), "A Steam title with genres needs no lookup.");
        var title = Query(context => context.GameTitles.Single(game => game.TitleId == "1234"));
        Assert.That(title.ArtUrl, Is.EqualTo("https://store-images.s-microsoft.com/image/apps.super?w=960"));
        Assert.That(title.Genres, Is.EqualTo("Shooter"), "Genres found earlier are kept when the lookup finds none.");
    }

    [Test]
    public async Task StoresGenresFromThePollAndLooksUpTheRest()
    {
        var psn = Entry(ActivityPlatform.Psn, "ppsa1", 100, null);
        psn.Genres = new List<string> { "ACTION", "ADVENTURE" };
        _stores.Steam = """{"20":{"success":true,"data":{"genres":[{"id":"1","description":"Action"},{"id":"3","description":"RPG"}]}}}""";
        _stores.Xbox = """{"Products":[{"Properties":{"Category":"Shooter","Categories":["Shooter","Action & adventure"]}}]}""";

        await CreatePoller(new ActivityFeedCache(),
            new FakeProvider(ActivityPlatform.Psn, () => new List<ActivityEntry> { psn }),
            new FakeProvider(ActivityPlatform.Steam, () => new List<ActivityEntry> { Entry(ActivityPlatform.Steam, "20", 50, 5) }),
            new FakeProvider(ActivityPlatform.Xbox, () => new List<ActivityEntry> { Entry(ActivityPlatform.Xbox, "1234", 70, null) })).PollOnce(CancellationToken.None);

        var genres = Query(context => context.GameTitles.ToDictionary(title => title.Platform, title => title.Genres));
        Assert.That(genres[ActivityPlatform.Psn], Is.EqualTo("ACTION|ADVENTURE"));
        Assert.That(genres[ActivityPlatform.Steam], Is.EqualTo("Action|RPG"));
        Assert.That(genres[ActivityPlatform.Xbox], Is.EqualTo("Shooter|Action & adventure"));
        Assert.That(_stores.Requests, Has.Some.Contains("appids=20&filters=genres"));
        Assert.That(_stores.Requests, Has.Some.Contains("value=1234&alternateId=XboxTitleId"));
    }

    [Test]
    public async Task RetriesAFailedGenreLookupOnlyAfterAWeek()
    {
        _stores.Steam = null;
        var poller = CreatePoller(new ActivityFeedCache(), new FakeProvider(ActivityPlatform.Steam, () => new List<ActivityEntry> { Entry(ActivityPlatform.Steam, "20", 50, 5) }));

        await poller.PollOnce(CancellationToken.None);
        _time.Advance(TimeSpan.FromDays(1));
        await poller.PollOnce(CancellationToken.None);
        Assert.That(_stores.Requests, Has.Count.EqualTo(1));

        _time.Advance(TimeSpan.FromDays(7));
        await poller.PollOnce(CancellationToken.None);
        Assert.That(_stores.Requests, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task PrunesOldRowsButKeepsEachTitlesBaselineSnapshot()
    {
        var now = _time.GetUtcNow().UtcDateTime;
        Query(context =>
        {
            context.PlaytimeSnapshots.AddRange(
                Snapshot("old", 10, now.AddDays(-50)),
                Snapshot("old", 20, now.AddDays(-40)),
                Snapshot("old", 30, now.AddDays(-5)),
                Snapshot("idle", 99, now.AddDays(-90)));
            context.PlaytimeHours.AddRange(
                new PlaytimeHourRecord { Platform = ActivityPlatform.Steam, TitleId = "old", HourStart = now.AddDays(-401), Minutes = 30 },
                new PlaytimeHourRecord { Platform = ActivityPlatform.Steam, TitleId = "old", HourStart = now.AddDays(-399), Minutes = 30 });
            context.GameTitles.AddRange(
                new GameTitleRecord { Platform = ActivityPlatform.Steam, TitleId = "gone", Title = "Gone", FirstSeenAt = now.AddDays(-500), LastSeenAt = now.AddDays(-450) },
                new GameTitleRecord { Platform = ActivityPlatform.Steam, TitleId = "old", Title = "Old", FirstSeenAt = now.AddDays(-500), LastSeenAt = now.AddDays(-450) });
            context.SaveChanges();
            return 0;
        });

        await CreatePoller(new ActivityFeedCache()).PollOnce(CancellationToken.None);

        Assert.That(Query(context => context.PlaytimeSnapshots.OrderBy(snapshot => snapshot.CapturedAt).Select(snapshot => snapshot.TitleId + ":" + snapshot.LifetimeMinutes).ToList()),
            Is.EqualTo(new[] { "idle:99", "old:20", "old:30" }));
        Assert.That(Query(context => context.PlaytimeHours.Count()), Is.EqualTo(1));
        Assert.That(Query(context => context.GameTitles.Select(title => title.TitleId).ToList()), Is.EqualTo(new[] { "old" }));
    }

    [Test]
    public async Task PrunesPlayedInYearRowsWithTheUnlocksAndKeepsTheirTitlesUntilThen()
    {
        var now = _time.GetUtcNow().UtcDateTime;
        Query(context =>
        {
            context.TitlePlayYears.AddRange(
                new TitlePlayYearRecord { Platform = ActivityPlatform.Psn, TitleId = "old", Year = 2024, LastPlayedAt = new DateTime(2024, 12, 1) },
                new TitlePlayYearRecord { Platform = ActivityPlatform.Psn, TitleId = "kept", Year = 2025, LastPlayedAt = new DateTime(2025, 1, 2) });
            context.GameTitles.AddRange(
                new GameTitleRecord { Platform = ActivityPlatform.Psn, TitleId = "old", Title = "Old", FirstSeenAt = now.AddDays(-700), LastSeenAt = now.AddDays(-650) },
                new GameTitleRecord { Platform = ActivityPlatform.Psn, TitleId = "kept", Title = "Kept", FirstSeenAt = now.AddDays(-700), LastSeenAt = now.AddDays(-650) });
            context.SaveChanges();
            return 0;
        });

        await CreatePoller(new ActivityFeedCache()).PollOnce(CancellationToken.None);

        Assert.That(Query(context => context.TitlePlayYears.Select(row => row.TitleId).ToList()), Is.EqualTo(new[] { "kept" }));
        Assert.That(Query(context => context.GameTitles.Select(title => title.TitleId).ToList()), Is.EqualTo(new[] { "kept" }));
        Assert.That(Query(context => context.YearReviews.Select(review => review.Year).ToList()), Is.EqualTo(new[] { 2024 }),
            "The 2024 review is saved before its last rows go.");
    }

    private T Query<T>(Func<DatabaseContext, T> query)
    {
        using var scope = _services.CreateScope();
        return query(scope.ServiceProvider.GetRequiredService<DatabaseContext>());
    }

    private static PlaytimeSnapshotRecord Snapshot(string titleId, int lifetime, DateTime capturedAt) => new()
    {
        Platform = ActivityPlatform.Steam,
        TitleId = titleId,
        Title = titleId,
        LifetimeMinutes = lifetime,
        CapturedAt = capturedAt
    };

    private ActivityPoller CreatePoller(ActivityFeedCache cache, params IActivityProvider[] providers)
    {
        var genres = new GenreLookup(new FakePsnHttpClientFactory(_stores), NullLogger<GenreLookup>.Instance);
        var community = new CommunityPlaytimeLookup(new FakePsnHttpClientFactory(_stores), NullLogger<CommunityPlaytimeLookup>.Instance) { RequestGap = TimeSpan.Zero };
        // No IGDB credentials: the lookup does nothing (it has its own tests).
        var igdb = new IgdbLookup(new IgdbClient(new FakePsnHttpClientFactory(_stores), _time, null, null), NullLogger<IgdbLookup>.Instance);
        return new ActivityPoller(providers, cache, _services.GetRequiredService<IServiceScopeFactory>(), NullLogger<ActivityPoller>.Instance, _time, genres, community, igdb,
            new Citr0sApp.Api.Features.YearReview.YearReviewSettings(TimeZoneInfo.Utc));
    }

    /// <summary>Answers the Steam store and Microsoft catalogue genre lookups; a null body is a 404.</summary>
    private sealed class StoreStub : HttpMessageHandler
    {
        public string? Steam { get; set; }
        public string? Xbox { get; set; }
        public string? SteamSpy { get; set; }
        public List<string> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            Requests.Add(url);
            var body = url.Contains("store.steampowered.com", StringComparison.Ordinal) ? Steam
                : url.Contains("steamspy.com", StringComparison.Ordinal) ? SteamSpy
                : Xbox;
            return Task.FromResult(body == null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private static ActivityEntry Entry(string platform, string titleId, int? lifetime, int? recent, DateTime? lastPlayed = null) => new()
    {
        Platform = platform,
        TitleId = titleId,
        Title = "Title " + titleId,
        ImageUrls = new List<string> { "https://example.com/" + titleId + ".jpg" },
        LastPlayed = lastPlayed ?? new DateTime(2026, 12, 19, 21, 0, 0, DateTimeKind.Utc),
        LifetimeMinutes = lifetime,
        RecentMinutes = recent
    };

    private sealed class FakeProvider(string platform, Func<List<ActivityEntry>> next) : IActivityProvider
    {
        public Func<List<ActivityEntry>> Next { get; set; } = next;
        public Func<List<ActivityEntry>>? Played { get; init; }
        public Func<List<ActivityEntry>>? Titles { get; init; }
        public Func<List<ActivityEntry>>? KnownTotals { get; init; }
        public Func<PlatformProfile?>? Profile { get; set; }
        public Func<PlatformLibrary?>? Library { get; set; }
        public bool Configured { get; init; } = true;
        public string Platform => platform;
        public bool IsConfigured => Configured;

        public Task<ActivityPollResult> Poll(CancellationToken cancellationToken) =>
            Task.FromResult(new ActivityPollResult
            {
                Entries = Next(),
                Played = Played?.Invoke() ?? new List<ActivityEntry>(),
                Titles = Titles?.Invoke() ?? new List<ActivityEntry>(),
                KnownTotals = KnownTotals?.Invoke() ?? new List<ActivityEntry>(),
                Profile = Profile?.Invoke(),
                Library = Library?.Invoke()
            });
    }

    private sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
