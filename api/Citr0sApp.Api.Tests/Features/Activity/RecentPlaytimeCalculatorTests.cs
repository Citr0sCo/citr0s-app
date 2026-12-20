using Citr0sApp.Api.Data.Records;
using Citr0sApp.Api.Features.Activity;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
public sealed class RecentPlaytimeCalculatorTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public void UsesTheSnapshotInForceTwoWeeksAgoAsTheBaseline()
    {
        var history = new[]
        {
            Snapshot(Now.AddDays(-30), 100),
            Snapshot(Now.AddDays(-16), 400),
            Snapshot(Now.AddDays(-3), 700)
        };

        var (minutes, isPartial) = RecentPlaytimeCalculator.Calculate(history, 760, Now);

        Assert.That(minutes, Is.EqualTo(360));
        Assert.That(isPartial, Is.False);
    }

    [Test]
    public void FallsBackToTheFirstSnapshotWhenTrackingIsYoungerThanTwoWeeks()
    {
        var history = new[] { Snapshot(Now.AddDays(-2), 500), Snapshot(Now.AddDays(-5), 300) };

        var (minutes, isPartial) = RecentPlaytimeCalculator.Calculate(history, 620, Now);

        Assert.That(minutes, Is.EqualTo(320));
        Assert.That(isPartial, Is.True);
    }

    [Test]
    public void ReturnsZeroPartialWithoutHistory()
    {
        var (minutes, isPartial) = RecentPlaytimeCalculator.Calculate(Array.Empty<PlaytimeSnapshotRecord>(), 620, Now);

        Assert.That(minutes, Is.EqualTo(0));
        Assert.That(isPartial, Is.True);
    }

    [Test]
    public void IgnoresSnapshotsWithoutLifetimeMinutesAndNeverGoesNegative()
    {
        var history = new[] { Snapshot(Now.AddDays(-20), null), Snapshot(Now.AddDays(-15), 900) };

        var (minutes, isPartial) = RecentPlaytimeCalculator.Calculate(history, 850, Now);

        Assert.That(minutes, Is.EqualTo(0));
        Assert.That(isPartial, Is.False);
    }

    private static PlaytimeSnapshotRecord Snapshot(DateTime capturedAt, int? lifetimeMinutes) => new()
    {
        Platform = ActivityPlatform.Psn,
        TitleId = "title",
        Title = "Title",
        LifetimeMinutes = lifetimeMinutes,
        CapturedAt = capturedAt
    };
}
