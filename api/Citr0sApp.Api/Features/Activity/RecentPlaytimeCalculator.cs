using Citr0sApp.Api.Data.Records;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Derives two-week playtime for platforms that only report lifetime minutes.
/// </summary>
public static class RecentPlaytimeCalculator
{
    public static readonly TimeSpan Window = TimeSpan.FromDays(14);

    /// <param name="history">Change-only snapshots of one title, in any order.</param>
    /// <param name="currentLifetimeMinutes">The lifetime minutes reported now.</param>
    /// <param name="now">The time the current value was read.</param>
    /// <returns>
    /// Minutes played since the snapshot in force two weeks ago. When tracking began less than
    /// two weeks ago, minutes since the first snapshot, with <c>IsPartial</c> set.
    /// </returns>
    public static (int Minutes, bool IsPartial) Calculate(IEnumerable<PlaytimeSnapshotRecord> history, int currentLifetimeMinutes, DateTime now)
    {
        var withLifetime = history
            .Where(snapshot => snapshot.LifetimeMinutes.HasValue && snapshot.CapturedAt <= now)
            .OrderBy(snapshot => snapshot.CapturedAt)
            .ToList();

        if (withLifetime.Count == 0)
            return (0, true);

        var windowStart = now - Window;
        var baseline = withLifetime.LastOrDefault(snapshot => snapshot.CapturedAt <= windowStart);
        var isPartial = baseline == null;
        baseline ??= withLifetime[0];

        return (Math.Max(0, currentLifetimeMinutes - baseline.LifetimeMinutes!.Value), isPartial);
    }
}
