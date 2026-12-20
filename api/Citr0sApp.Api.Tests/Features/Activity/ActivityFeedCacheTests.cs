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
        cache.Update(ActivityPlatform.Steam, new[] { Entry(ActivityPlatform.Steam, "a", Now.AddDays(-3)), Entry(ActivityPlatform.Steam, "b", null) }, Now);
        cache.Update(ActivityPlatform.Xbox, new[] { Entry(ActivityPlatform.Xbox, "c", Now.AddHours(-1)) }, Now);

        var feed = cache.GetFeed();

        Assert.That(feed.Entries.Select(entry => entry.TitleId), Is.EqualTo(new[] { "c", "a", "b" }));
        Assert.That(feed.Platforms.Select(platform => platform.Platform), Is.EqualTo(new[] { ActivityPlatform.Steam, ActivityPlatform.Xbox }));
        Assert.That(feed.HasError, Is.False);
    }

    [Test]
    public void KeepsTheLastGoodEntriesWhenAPollFails()
    {
        var cache = new ActivityFeedCache();
        cache.Update(ActivityPlatform.Steam, new[] { Entry(ActivityPlatform.Steam, "a", Now) }, Now);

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

    private static ActivityEntry Entry(string platform, string titleId, DateTime? lastPlayed) => new()
    {
        Platform = platform,
        TitleId = titleId,
        Title = titleId,
        LastPlayed = lastPlayed
    };
}
