using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Citr0sApp.Api.Features.Activity.Types;
using Citr0sApp.Api.Features.YearReview;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// A platform's recently played games from the feed, with what the database knows about each:
/// genres and artwork, the achievement set as last read, the newest unlocks and, for Steam,
/// how long other owners play it.
/// </summary>
public sealed class RecentGames
{
    public const int LatestUnlockCount = 3;

    private readonly DatabaseContext _context;
    private readonly ActivityFeedCache _cache;

    public RecentGames(DatabaseContext context, ActivityFeedCache cache)
    {
        _context = context;
        _cache = cache;
    }

    /// <summary>Null when the platform is unknown or has never been polled.</summary>
    public async Task<RecentGamesResponse?> Get(string platform, CancellationToken cancellationToken)
    {
        if (_cache.GetPlatform(platform) is not var (entries, status))
            return null;

        var titleIds = entries.Select(entry => entry.TitleId).ToList();
        var titles = await _context.GameTitles.AsNoTracking()
            .Where(title => title.Platform == platform && titleIds.Contains(title.TitleId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var sets = await _context.AchievementSyncs.AsNoTracking()
            .Where(sync => sync.Platform == platform && sync.AchievementCount > 0)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var setIds = Match(entries, sets).Values.Select(set => set.TitleId).Distinct().ToList();
        var unlocks = await _context.AchievementUnlocks.AsNoTracking()
            .Where(unlock => unlock.Platform == platform && setIds.Contains(unlock.TitleId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new RecentGamesResponse
        {
            Platform = platform,
            Status = status,
            Games = Build(entries, titles, sets, unlocks)
        };
    }

    /// <summary>One game per entry, in the entries' order.</summary>
    public static List<RecentGame> Build(
        IReadOnlyList<ActivityEntry> entries,
        IEnumerable<GameTitleRecord> titles,
        IReadOnlyList<AchievementSyncRecord> sets,
        IEnumerable<AchievementUnlockRecord> unlocks)
    {
        var titlesById = titles.ToDictionary(title => title.TitleId);
        var setsByEntry = Match(entries, sets);
        var unlocksBySet = unlocks.ToLookup(unlock => unlock.TitleId);

        return entries.Select(entry =>
        {
            titlesById.TryGetValue(entry.TitleId, out var title);
            setsByEntry.TryGetValue(entry, out var set);
            return new RecentGame
            {
                Platform = entry.Platform,
                TitleId = entry.TitleId,
                Title = entry.Title,
                ImageUrls = entry.ImageUrls,
                ArtUrl = entry.ArtUrl ?? title?.ArtUrl,
                StoreUrl = entry.StoreUrl,
                LastPlayed = entry.LastPlayed,
                RecentMinutes = entry.RecentMinutes,
                RecentIsPartial = entry.RecentIsPartial,
                LifetimeMinutes = entry.LifetimeMinutes,
                LifetimeIsTracked = entry.LifetimeIsTracked,
                Genres = GenreNames.Normalize(title?.Genres),
                Achievements = set == null ? null : ToAchievements(set, unlocksBySet[set.TitleId]),
                Community = title?.CommunityAverageMinutes is > 0
                    ? new CommunityPlaytime { AverageMinutes = title.CommunityAverageMinutes.Value, MedianMinutes = title.CommunityMedianMinutes }
                    : null,
                TimeToBeat = title != null && (title.TimeToBeatMainMinutes ?? title.TimeToBeatExtrasMinutes ?? title.TimeToBeatCompletionistMinutes) != null
                    ? new TimeToBeat
                    {
                        MainMinutes = title.TimeToBeatMainMinutes,
                        ExtrasMinutes = title.TimeToBeatExtrasMinutes,
                        CompletionistMinutes = title.TimeToBeatCompletionistMinutes,
                        Submissions = title.TimeToBeatSubmissions ?? 0
                    }
                    : null,
                ReleaseDate = title?.ReleaseDate,
                Rating = title?.IgdbRating,
                RatingCount = title?.IgdbRating == null ? null : title.IgdbRatingCount
            };
        }).ToList();
    }

    /// <summary>
    /// Each entry's achievement set: the set with the entry's ID (Steam, Xbox), otherwise the set
    /// with the same name (PSN games and trophy sets have different IDs), the most unlocked first.
    /// </summary>
    private static Dictionary<ActivityEntry, AchievementSyncRecord> Match(IEnumerable<ActivityEntry> entries, IReadOnlyList<AchievementSyncRecord> sets)
    {
        var byId = sets.ToDictionary(set => set.TitleId);
        var byName = sets
            .Where(set => !string.IsNullOrEmpty(set.TitleName))
            .GroupBy(set => TitleNames.ForMatching(set.TitleName!))
            .Where(group => group.Key.Length > 0)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(set => set.UnlockedCount ?? 0).First());

        var matched = new Dictionary<ActivityEntry, AchievementSyncRecord>(ReferenceEqualityComparer.Instance);
        foreach (var entry in entries)
        {
            var set = byId.GetValueOrDefault(entry.TitleId) ?? byName.GetValueOrDefault(TitleNames.ForMatching(entry.Title));
            if (set != null)
                matched[entry] = set;
        }

        return matched;
    }

    private static GameAchievements ToAchievements(AchievementSyncRecord set, IEnumerable<AchievementUnlockRecord> unlocks)
    {
        var kept = unlocks.ToList();
        var total = set.AchievementCount ?? 0;
        var unlocked = Math.Clamp(set.UnlockedCount ?? 0, 0, total);
        var rarest = kept
            .Where(unlock => unlock.RarityPercent.HasValue)
            .OrderBy(unlock => unlock.RarityPercent)
            .ThenByDescending(unlock => unlock.UnlockedAt)
            .FirstOrDefault();

        return new GameAchievements
        {
            Unlocked = unlocked,
            Total = total,
            Completion = total > 0 ? unlocked * 100.0 / total : 0,
            AverageCompletion = set.AverageCompletion,
            SyncedAt = DateTime.SpecifyKind(set.SyncedAt, DateTimeKind.Utc),
            LatestUnlocks = kept
                .OrderByDescending(unlock => unlock.UnlockedAt)
                .Take(LatestUnlockCount)
                .Select(ToUnlock)
                .ToList(),
            RarestUnlock = rarest == null ? null : ToUnlock(rarest)
        };
    }

    private static RecentUnlock ToUnlock(AchievementUnlockRecord unlock) => new()
    {
        Name = unlock.Name,
        IconUrl = unlock.IconUrl,
        UnlockedAt = DateTime.SpecifyKind(unlock.UnlockedAt, DateTimeKind.Utc),
        RarityPercent = unlock.RarityPercent,
        TrophyType = unlock.TrophyType,
        Gamerscore = unlock.Gamerscore
    };
}
