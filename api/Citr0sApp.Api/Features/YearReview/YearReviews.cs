using System.Text.Json;
using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Citr0sApp.Api.Features.Activity;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.YearReview;

/// <summary>
/// Serves year reviews: built live from the detailed rows while they exist, and from the saved
/// summary once cleanup is about to remove a year's rows.
/// </summary>
public sealed class YearReviews
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = null };

    private readonly DatabaseContext _context;
    private readonly TimeZoneInfo _timeZone;

    public YearReviews(DatabaseContext context, YearReviewSettings settings)
    {
        _context = context;
        _timeZone = settings.TimeZone;
    }

    /// <summary>Every year with tracked playtime, unlocks, a reported play or a saved review, newest first.</summary>
    public async Task<List<int>> GetYears(CancellationToken cancellationToken)
    {
        var years = new SortedSet<int>(await _context.YearReviews.Select(review => review.Year).ToListAsync(cancellationToken).ConfigureAwait(false));

        AddRange(years,
            await _context.PlaytimeHours.MinAsync(hour => (DateTime?)hour.HourStart, cancellationToken).ConfigureAwait(false),
            await _context.PlaytimeHours.MaxAsync(hour => (DateTime?)hour.HourStart, cancellationToken).ConfigureAwait(false));
        AddRange(years,
            await _context.AchievementUnlocks.MinAsync(unlock => (DateTime?)unlock.UnlockedAt, cancellationToken).ConfigureAwait(false),
            await _context.AchievementUnlocks.MaxAsync(unlock => (DateTime?)unlock.UnlockedAt, cancellationToken).ConfigureAwait(false));
        years.UnionWith(await _context.TitlePlayYears.Select(row => row.Year).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false));

        return years.Reverse().ToList();
    }

    /// <summary>The saved review when there is one, otherwise one built now. Null for a year with no data.</summary>
    public async Task<Types.YearReview?> Get(int year, DateTime now, CancellationToken cancellationToken)
    {
        var saved = await _context.YearReviews.AsNoTracking().SingleOrDefaultAsync(review => review.Year == year, cancellationToken).ConfigureAwait(false);
        if (saved != null)
        {
            var review = JsonSerializer.Deserialize<Types.YearReview>(saved.Json, JsonOptions)!;
            review.IsSaved = true;
            return review;
        }

        var built = await Build(year, now, cancellationToken).ConfigureAwait(false);
        return IsEmpty(built) ? null : built;
    }

    /// <summary>
    /// Saves the review of every year that cleanup is about to take rows from (hourly playtime
    /// older than <paramref name="hoursBefore"/>, unlocks older than <paramref name="unlocksBefore"/>),
    /// unless it was saved already. Returns the years saved.
    /// </summary>
    public async Task<List<int>> SaveYearsBeforePruning(DateTime hoursBefore, DateTime unlocksBefore, DateTime now, CancellationToken cancellationToken)
    {
        var years = new SortedSet<int>();
        AddRange(years,
            await _context.PlaytimeHours.MinAsync(hour => (DateTime?)hour.HourStart, cancellationToken).ConfigureAwait(false),
            await _context.PlaytimeHours.Where(hour => hour.HourStart < hoursBefore).MaxAsync(hour => (DateTime?)hour.HourStart, cancellationToken).ConfigureAwait(false));
        AddRange(years,
            await _context.AchievementUnlocks.MinAsync(unlock => (DateTime?)unlock.UnlockedAt, cancellationToken).ConfigureAwait(false),
            await _context.AchievementUnlocks.Where(unlock => unlock.UnlockedAt < unlocksBefore).MaxAsync(unlock => (DateTime?)unlock.UnlockedAt, cancellationToken).ConfigureAwait(false));
        // Played-in-year rows are pruned with the unlocks (see ActivityRetention).
        years.UnionWith(await _context.TitlePlayYears.Where(row => row.Year < unlocksBefore.Year).Select(row => row.Year).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false));

        var alreadySaved = await _context.YearReviews.Select(review => review.Year).ToListAsync(cancellationToken).ConfigureAwait(false);
        var saved = new List<int>();
        foreach (var year in years.Except(alreadySaved))
        {
            var review = await Build(year, now, cancellationToken).ConfigureAwait(false);
            if (IsEmpty(review))
                continue;

            _context.YearReviews.Add(new YearReviewRecord { Year = year, GeneratedAt = now, Json = JsonSerializer.Serialize(review, JsonOptions) });
            saved.Add(year);
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return saved;
    }

    private async Task<Types.YearReview> Build(int year, DateTime now, CancellationToken cancellationToken)
    {
        var (start, end) = YearReviewBuilder.YearRange(year, _timeZone);

        var hours = await _context.PlaytimeHours.AsNoTracking()
            .Where(hour => hour.HourStart >= start && hour.HourStart < end)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var unlocks = await _context.AchievementUnlocks.AsNoTracking()
            .Where(unlock => unlock.UnlockedAt >= start && unlock.UnlockedAt < end)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var titles = (await _context.GameTitles.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToDictionary(title => (title.Platform, title.TitleId));
        var plays = await _context.TitlePlayYears.AsNoTracking()
            .Where(row => row.Year == year)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var sets = await _context.AchievementSyncs.AsNoTracking()
            .Where(set => set.AchievementCount > 0)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        // Every platform's: only Steam has an average to set them against, but the owner's own time shows for all.
        // Lifetime minutes only ever grow.
        var lifetime = await _context.PlaytimeSnapshots.AsNoTracking()
            .Where(snapshot => snapshot.LifetimeMinutes != null)
            .GroupBy(snapshot => new { snapshot.Platform, snapshot.TitleId })
            .Select(group => new { group.Key.Platform, group.Key.TitleId, Minutes = group.Max(snapshot => snapshot.LifetimeMinutes)!.Value })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var community = new CommunityData
        {
            AchievementSets = sets,
            LifetimeMinutes = lifetime.ToDictionary(item => (item.Platform, item.TitleId), item => item.Minutes)
        };

        return YearReviewBuilder.Build(year, _timeZone, hours, titles, unlocks, now, plays, community);
    }

    private static bool IsEmpty(Types.YearReview review) => review.Playtime == null && review.Achievements == null && review.Games == null;

    /// <summary>Adds every local year from the first instant to the last.</summary>
    private void AddRange(SortedSet<int> years, DateTime? first, DateTime? last)
    {
        if (first is not { } from || last is not { } to || to < from)
            return;

        var fromYear = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(from, DateTimeKind.Utc), _timeZone).Year;
        var toYear = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(to, DateTimeKind.Utc), _timeZone).Year;
        for (var year = fromYear; year <= toYear; year++)
            years.Add(year);
    }
}
