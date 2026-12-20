using Citr0sApp.Api.Data;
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

    private ActivityPoller CreatePoller(ActivityFeedCache cache, params IActivityProvider[] providers)
    {
        return new ActivityPoller(providers, cache, _services.GetRequiredService<IServiceScopeFactory>(), NullLogger<ActivityPoller>.Instance, _time);
    }

    private static ActivityEntry Entry(string platform, string titleId, int lifetime, int? recent) => new()
    {
        Platform = platform,
        TitleId = titleId,
        Title = "Title " + titleId,
        ImageUrls = new List<string> { "https://example.com/" + titleId + ".jpg" },
        LastPlayed = new DateTime(2026, 12, 19, 21, 0, 0, DateTimeKind.Utc),
        LifetimeMinutes = lifetime,
        RecentMinutes = recent
    };

    private sealed class FakeProvider(string platform, Func<List<ActivityEntry>> next) : IActivityProvider
    {
        public Func<List<ActivityEntry>> Next { get; set; } = next;
        public bool Configured { get; init; } = true;
        public string Platform => platform;
        public bool IsConfigured => Configured;

        public Task<ActivityPollResult> Poll(CancellationToken cancellationToken) => Task.FromResult(new ActivityPollResult { Entries = Next() });
    }

    private sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
