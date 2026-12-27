using Citr0sApp.Api.Features.Activity;
using NUnit.Framework;
using Observation = Citr0sApp.Api.Features.Activity.PlaytimeAttribution.Observation;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
public sealed class PlaytimeAttributionTests
{
    private static DateTime At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, DateTimeKind.Utc);

    [Test]
    public void PlacesLiveUpdatesInTheMinutesBeforeThePoll()
    {
        var slices = PlaytimeAttribution.Split(
            new Observation(100, At(20, 9, 50), At(20, 10, 0)),
            new Observation(115, At(20, 10, 14), At(20, 10, 15)));

        // Ends at the new last-played time, which moved.
        Assert.That(slices, Is.EqualTo(new[] { (At(20, 9), 1.0), (At(20, 10), 14.0) }));
    }

    [Test]
    public void SpreadsASessionReportedWhenItEndedBackOverTheHoursItLasted()
    {
        // Three hours show up in one poll, the session ended at 23:30.
        var slices = PlaytimeAttribution.Split(
            new Observation(1000, At(18, 20, 0), At(20, 23, 30)),
            new Observation(1180, At(20, 23, 30), At(20, 23, 45)));

        Assert.That(slices, Is.EqualTo(new[] { (At(20, 20), 30.0), (At(20, 21), 60.0), (At(20, 22), 60.0), (At(20, 23), 30.0) }));
        Assert.That(slices.Sum(slice => slice.Minutes), Is.EqualTo(180));
    }

    [Test]
    public void UsesThePollTimeWhenLastPlayedDidNotMove()
    {
        var slices = PlaytimeAttribution.Split(
            new Observation(100, At(20, 8), At(20, 10, 0)),
            new Observation(110, At(20, 8), At(20, 10, 15)));

        Assert.That(slices, Is.EqualTo(new[] { (At(20, 10), 10.0) }));
    }

    [Test]
    public void NeverStartsBeforeThePreviousSessionEnded()
    {
        // 120 minutes reported, but the previous session only ended 60 minutes before this one did.
        var slices = PlaytimeAttribution.Split(
            new Observation(100, At(20, 9), At(20, 9, 5)),
            new Observation(220, At(20, 10), At(20, 10, 5)));

        Assert.That(slices, Is.EqualTo(new[] { (At(20, 9), 120.0) }));
    }

    [TestCase(100, 100)]
    [TestCase(100, 90)]
    public void IgnoresUnchangedOrShrinkingPlaytime(int before, int after)
    {
        Assert.That(PlaytimeAttribution.Split(new Observation(before, null, At(20, 9)), new Observation(after, null, At(20, 10))), Is.Empty);
    }

    [Test]
    public void IgnoresTitlesWithoutLifetimeMinutes()
    {
        Assert.That(PlaytimeAttribution.Split(new Observation(null, null, At(20, 9)), new Observation(50, null, At(20, 10))), Is.Empty);
        Assert.That(PlaytimeAttribution.Split(new Observation(50, null, At(20, 9)), new Observation(null, null, At(20, 10))), Is.Empty);
    }
}
