using Citr0sApp.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Keeps the activity tables from growing forever. Raw snapshots are only needed for the
/// two-week figures; hourly playtime and unlocks for the year in review.
/// </summary>
public static class ActivityRetention
{
    /// <summary>Raw snapshots older than this are deleted, except each title's newest known total before the cut-off (its baseline).</summary>
    public static readonly TimeSpan SnapshotRetention = TimeSpan.FromDays(30);

    /// <summary>About 13 months: a full year plus time to build its review.</summary>
    public static readonly TimeSpan HourRetention = TimeSpan.FromDays(400);

    public static async Task<(int Snapshots, int Hours, int Titles, int Unlocks, int PlayYears)> Prune(DatabaseContext context, DateTime now, CancellationToken cancellationToken)
    {
        var snapshotCutoff = now - SnapshotRetention;
        var snapshots = await context.PlaytimeSnapshots
            .Where(snapshot => snapshot.CapturedAt < snapshotCutoff
                && context.PlaytimeSnapshots.Any(newer => newer.Platform == snapshot.Platform
                    && newer.TitleId == snapshot.TitleId
                    && newer.CapturedAt > snapshot.CapturedAt
                    && (newer.LifetimeMinutes != null || snapshot.LifetimeMinutes == null)
                    && newer.CapturedAt < snapshotCutoff))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        var hourCutoff = now - HourRetention;
        var hours = await context.PlaytimeHours
            .Where(hour => hour.HourStart < hourCutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        // Played-in-year rows go with the unlocks: both cover 1 January of last year onwards.
        var historyStart = AchievementSync.HistoryStart(now);
        var playYears = await context.TitlePlayYears
            .Where(row => row.Year < historyStart.Year)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        // A title is only needed while its hours or played-in-year rows are; one seen recently stays so its genres are not looked up again.
        var titles = await context.GameTitles
            .Where(title => title.LastSeenAt < hourCutoff
                && !context.PlaytimeHours.Any(hour => hour.Platform == title.Platform && hour.TitleId == title.TitleId)
                && !context.TitlePlayYears.Any(row => row.Platform == title.Platform && row.TitleId == title.TitleId))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        // Unlocks are kept from 1 January of last year, as far back as the backfill reads.
        var unlocks = await context.AchievementUnlocks
            .Where(unlock => unlock.UnlockedAt < historyStart)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        return (snapshots, hours, titles, unlocks, playYears);
    }
}
