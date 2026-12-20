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

    /// <summary>
    /// Writes a snapshot for each entry whose playtime or last-played time changed since its latest
    /// snapshot, adds the minutes gained to the hourly playtime, and keeps the title list current.
    /// </summary>
    public async Task Record(IEnumerable<ActivityEntry> entries, DateTime capturedAt, CancellationToken cancellationToken)
    {
        foreach (var entry in entries)
        {
            await UpsertTitle(entry, capturedAt, cancellationToken).ConfigureAwait(false);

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

            if (latest != null)
            {
                var slices = PlaytimeAttribution.Split(
                    new PlaytimeAttribution.Observation(latest.LifetimeMinutes, AsUtc(latest.LastPlayedAt), AsUtc(latest.CapturedAt)),
                    new PlaytimeAttribution.Observation(entry.LifetimeMinutes, entry.LastPlayed, capturedAt));
                await AddHours(entry, slices, cancellationToken).ConfigureAwait(false);
            }
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Keeps the title list current for every title the platform reports as played recently, and
    /// notes the year of each one's last play, so a year's games are known without hourly playtime.
    /// </summary>
    public async Task RecordTitles(IEnumerable<ActivityEntry> titles, DateTime seenAt, CancellationToken cancellationToken)
    {
        var played = titles.Where(title => title.LastPlayed.HasValue).ToList();
        if (played.Count == 0)
            return;

        var years = played.Select(title => title.LastPlayed!.Value.Year).Distinct().ToList();
        var platforms = played.Select(title => title.Platform).Distinct().ToList();
        var existing = await _context.TitlePlayYears
            .Where(row => years.Contains(row.Year) && platforms.Contains(row.Platform))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var entry in played)
        {
            await UpsertTitle(entry, seenAt, cancellationToken).ConfigureAwait(false);

            var lastPlayed = AsUtc(entry.LastPlayed!.Value);
            var row = existing.FirstOrDefault(row => row.Platform == entry.Platform && row.TitleId == entry.TitleId && row.Year == lastPlayed.Year);
            if (row == null)
            {
                row = new TitlePlayYearRecord { Platform = entry.Platform, TitleId = entry.TitleId, Year = lastPlayed.Year, LastPlayedAt = lastPlayed };
                existing.Add(row);
                _context.TitlePlayYears.Add(row);
            }
            else if (lastPlayed > AsUtc(row.LastPlayedAt))
            {
                row.LastPlayedAt = lastPlayed;
            }
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task AddHours(ActivityEntry entry, List<(DateTime HourStart, double Minutes)> slices, CancellationToken cancellationToken)
    {
        if (slices.Count == 0)
            return;

        var first = slices[0].HourStart;
        var last = slices[^1].HourStart;
        var existing = await _context.PlaytimeHours
            .Where(hour => hour.Platform == entry.Platform && hour.TitleId == entry.TitleId && hour.HourStart >= first && hour.HourStart <= last)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var (hourStart, minutes) in slices)
        {
            var row = existing.FirstOrDefault(hour => hour.HourStart == hourStart);
            if (row != null)
                row.Minutes += minutes;
            else
                _context.PlaytimeHours.Add(new PlaytimeHourRecord { Platform = entry.Platform, TitleId = entry.TitleId, HourStart = hourStart, Minutes = minutes });
        }
    }

    private async Task UpsertTitle(ActivityEntry entry, DateTime seenAt, CancellationToken cancellationToken)
    {
        var title = await _context.GameTitles.FindAsync(new object[] { entry.Platform, entry.TitleId }, cancellationToken).ConfigureAwait(false);
        if (title == null)
        {
            title = new GameTitleRecord { Platform = entry.Platform, TitleId = entry.TitleId, FirstSeenAt = seenAt };
            _context.GameTitles.Add(title);
        }

        title.Title = entry.Title;
        title.ImageUrl = entry.ImageUrls.FirstOrDefault() ?? title.ImageUrl;
        title.ArtUrl = entry.ArtUrl ?? title.ArtUrl;
        title.LastSeenAt = seenAt;
        if (entry.Genres is { Count: > 0 })
        {
            title.Genres = string.Join(GenreSeparator, entry.Genres);
            title.GenresCheckedAt = seenAt;
        }
    }

    public const string GenreSeparator = "|";

    /// <summary>SQLite hands dates back unspecified; every stored date is UTC.</summary>
    private static DateTime? AsUtc(DateTime? value) => value.HasValue ? AsUtc(value.Value) : null;

    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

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
