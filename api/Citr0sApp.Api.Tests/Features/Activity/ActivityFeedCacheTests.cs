using Citr0sApp.Api.Features.Activity;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
public sealed class ActivityFeedCacheTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public void MergesPlatformsMostRecentlyPlayedFirstWithUnknownDatesLast()
    {
        var cache = new ActivityFeedCache();
        cache.Update(ActivityPlatform.Steam, Result(Entry(ActivityPlatform.Steam, "a", Now.AddDays(-3)), Entry(ActivityPlatform.Steam, "b", null)), Now);
        cache.Update(ActivityPlatform.Xbox, Result(Entry(ActivityPlatform.Xbox, "c", Now.AddHours(-1))), Now);

        var feed = cache.GetFeed();

        Assert.That(feed.Entries.Select(entry => entry.TitleId), Is.EqualTo(new[] { "c", "a", "b" }));
        Assert.That(feed.Platforms.Select(platform => platform.Platform), Is.EqualTo(new[] { ActivityPlatform.Steam, ActivityPlatform.Xbox }));
        Assert.That(feed.HasError, Is.False);
    }

    [Test]
    public void KeepsTheLastGoodEntriesWhenAPollFails()
    {
        var cache = new ActivityFeedCache();
        cache.Update(ActivityPlatform.Steam, Result(Entry(ActivityPlatform.Steam, "a", Now)), Now);

        cache.MarkFailure(ActivityPlatform.Steam);
        var feed = cache.GetFeed();

        Assert.That(feed.Entries, Has.Count.EqualTo(1));
        Assert.That(feed.Platforms[0].IsStale, Is.True);
        Assert.That(feed.Platforms[0].LastUpdatedAt, Is.EqualTo(Now));
        Assert.That(feed.HasError, Is.False);
    }

    [Test]
    public void ReportsAnErrorWhenNoPlatformHasEverSucceeded()
    {
        var cache = new ActivityFeedCache();
        cache.MarkFailure(ActivityPlatform.Steam);

        var feed = cache.GetFeed();

        Assert.That(feed.Entries, Is.Empty);
        Assert.That(feed.HasError, Is.True);
    }

    [Test]
    public void ReportsNoErrorBeforeTheFirstPoll()
    {
        var feed = new ActivityFeedCache().GetFeed();

        Assert.That(feed.Entries, Is.Empty);
        Assert.That(feed.HasError, Is.False);
    }

    [Test]
    public void KeepsTheLastProfileAndLibraryWhenAPollCouldNotReadThem()
    {
        var cache = new ActivityFeedCache();
        var profile = new PlatformProfile { Name = "Citr0s", Url = "https://example.com/citr0s" };
        var library = new PlatformLibrary { PlayedCount = 12, RecentlyActiveCount = 2, Gamerscore = 1000 };
        cache.Update(ActivityPlatform.Xbox, new ActivityPollResult { Profile = profile, Library = library }, Now);

        cache.Update(ActivityPlatform.Xbox, new ActivityPollResult(), Now.AddMinutes(10));
        var status = cache.GetFeed().Platforms.Single();

        Assert.That(status.Profile, Is.SameAs(profile));
        Assert.That(status.Library, Is.SameAs(library));
        Assert.That(status.LastUpdatedAt, Is.EqualTo(Now.AddMinutes(10)));
    }

    [Test]
    public void ServesOnePlatformMostRecentlyPlayedFirst()
    {
        var cache = new ActivityFeedCache();
        cache.Update(ActivityPlatform.Steam, Result(Entry(ActivityPlatform.Steam, "a", null), Entry(ActivityPlatform.Steam, "b", Now)), Now);
        cache.Update(ActivityPlatform.Xbox, Result(Entry(ActivityPlatform.Xbox, "c", Now)), Now);

        var (entries, status) = cache.GetPlatform(ActivityPlatform.Steam)!.Value;

        Assert.That(entries.Select(entry => entry.TitleId), Is.EqualTo(new[] { "b", "a" }));
        Assert.That(status.Platform, Is.EqualTo(ActivityPlatform.Steam));
        Assert.That(status.LastUpdatedAt, Is.EqualTo(Now));
        Assert.That(cache.GetPlatform(ActivityPlatform.Psn), Is.Null);
    }

    private static ActivityPollResult Result(params ActivityEntry[] entries) => new() { Entries = entries.ToList() };

    private static ActivityEntry Entry(string platform, string titleId, DateTime? lastPlayed) => new()
    {
        Platform = platform,
        TitleId = titleId,
        Title = titleId,
        LastPlayed = lastPlayed
    };
}
