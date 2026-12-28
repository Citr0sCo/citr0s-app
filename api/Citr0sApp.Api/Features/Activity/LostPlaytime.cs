using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Puts back minutes that earlier versions left out of the hourly playtime: those gained across a
/// poll in which the platform gave no total, and a new game's first ones. Works from the snapshots
/// still kept (about 30 days), and only adds what the hours do not hold, so it can run repeatedly.
/// </summary>
public static class LostPlaytime
{
    public readonly record struct Restored(string Platform, string Title, int Minutes);

    public static async Task<List<Restored>> Restore(DatabaseContext context, CancellationToken cancellationToken)
    {
        // Nintendo's hours are kept equal to its recorded total on every poll.
        var snapshots = await context.PlaytimeSnapshots.AsNoTracking()
            .Where(snapshot => snapshot.Platform != ActivityPlatform.Nintendo)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var hours = (await context.PlaytimeHours
                .GroupBy(hour => new { hour.Platform, hour.TitleId })
                .Select(group => new { group.Key.Platform, group.Key.TitleId, Minutes = group.Sum(hour => hour.Minutes) })
                .ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToDictionary(row => (row.Platform, row.TitleId), row => row.Minutes);
        var titles = await context.GameTitles.AsNoTracking()
            .Select(title => new { title.Platform, title.TitleId, title.FirstSeenAt })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var firstSeen = titles.ToDictionary(title => (title.Platform, title.TitleId), title => title.FirstSeenAt);
        var firstPolled = titles.GroupBy(title => title.Platform).ToDictionary(group => group.Key, group => group.Min(title => title.FirstSeenAt));

        var restored = new List<Restored>();
        foreach (var group in snapshots.GroupBy(snapshot => (snapshot.Platform, snapshot.TitleId)))
        {
            var rows = group.OrderBy(snapshot => snapshot.CapturedAt).ThenBy(snapshot => snapshot.Id).ToList();
            var first = rows.FirstOrDefault(row => row.LifetimeMinutes.HasValue);
            if (first == null)
                continue;

            var known = first;
            var gaps = new List<(PlaytimeSnapshotRecord From, PlaytimeSnapshotRecord To)>();
            PlaytimeSnapshotRecord? unplayed = null;
            if (firstSeen.TryGetValue(group.Key, out var seen)
                && NewGame.IsNew(seen, firstPolled[group.Key.Platform], first.CapturedAt, first.LifetimeMinutes!.Value, first.LastPlayedAt, first.CapturedAt))
            {
                unplayed = NewGame.Unplayed(first.Platform, first.TitleId, first.Title, first.ImageUrl, first.LifetimeMinutes.Value, first.LastPlayedAt, first.CapturedAt);
                gaps.Add((unplayed, first));
            }

            for (var index = rows.IndexOf(first) + 1; index < rows.Count; index++)
            {
                if (!(rows[index].LifetimeMinutes > known.LifetimeMinutes))
                    continue;
                if (rows[index - 1].LifetimeMinutes == null)
                    gaps.Add((known, rows[index]));
                known = rows[index];
            }

            var missing = known.LifetimeMinutes!.Value - (unplayed == null ? first.LifetimeMinutes!.Value : 0) - hours.GetValueOrDefault(group.Key);
            var added = 0;
            foreach (var (from, to) in gaps)
            {
                // Half a minute allows for the hours being fractions of the minutes they add up to.
                var gained = to.LifetimeMinutes!.Value - from.LifetimeMinutes!.Value;
                if (gained > missing - added + 0.5)
                    continue;

                var slices = PlaytimeAttribution.Split(Observe(from), Observe(to));
                await PlaytimeSnapshotStore.AddHours(context, group.Key.Platform, group.Key.TitleId, slices, cancellationToken).ConfigureAwait(false);
                // Saved now, so the next gap finds the hours this one added.
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                added += gained;
                if (from == unplayed)
                    context.PlaytimeSnapshots.Add(unplayed);
            }

            if (added > 0)
                restored.Add(new Restored(group.Key.Platform, known.Title, added));
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return restored;
    }

    private static PlaytimeAttribution.Observation Observe(PlaytimeSnapshotRecord snapshot) =>
        new(snapshot.LifetimeMinutes, PlaytimeSnapshotStore.AsUtc(snapshot.LastPlayedAt), PlaytimeSnapshotStore.AsUtc(snapshot.CapturedAt));
}
