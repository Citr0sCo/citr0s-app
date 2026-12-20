using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Activity;

public sealed class PlaytimeSnapshotStore
{
    private readonly DatabaseContext _context;

    public PlaytimeSnapshotStore(DatabaseContext context)
    {
        _context = context;
    }

    /// <summary>Writes a snapshot for each entry whose playtime or last-played time changed since its latest snapshot.</summary>
    public async Task Record(IEnumerable<ActivityEntry> entries, DateTime capturedAt, CancellationToken cancellationToken)
    {
        foreach (var entry in entries)
        {
            var latest = await _context.PlaytimeSnapshots
                .Where(snapshot => snapshot.Platform == entry.Platform && snapshot.TitleId == entry.TitleId)
                .OrderByDescending(snapshot => snapshot.CapturedAt)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            if (latest != null && latest.LifetimeMinutes == entry.LifetimeMinutes && latest.LastPlayedAt == entry.LastPlayed)
                continue;

            _context.PlaytimeSnapshots.Add(new PlaytimeSnapshotRecord
            {
                Platform = entry.Platform,
                TitleId = entry.TitleId,
                Title = entry.Title,
                ImageUrl = entry.ImageUrls.FirstOrDefault(),
                LifetimeMinutes = entry.LifetimeMinutes,
                LastPlayedAt = entry.LastPlayed,
                CapturedAt = capturedAt
            });
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Fills RecentMinutes from snapshot history for entries whose platform does not report it.</summary>
    public async Task FillDerivedRecentMinutes(IEnumerable<ActivityEntry> entries, DateTime now, CancellationToken cancellationToken)
    {
        foreach (var entry in entries.Where(entry => entry.RecentMinutes == null && entry.LifetimeMinutes.HasValue))
        {
            var history = await _context.PlaytimeSnapshots
                .AsNoTracking()
                .Where(snapshot => snapshot.Platform == entry.Platform && snapshot.TitleId == entry.TitleId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            var (minutes, isPartial) = RecentPlaytimeCalculator.Calculate(history, entry.LifetimeMinutes!.Value, now);
            entry.RecentMinutes = minutes;
            entry.RecentIsPartial = isPartial;
        }
    }
}
