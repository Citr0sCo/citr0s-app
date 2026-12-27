using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Keeps the unlocks table current. Each poll reads the titles whose progress marker changed
/// since they were last read, newest first and within the platform's per-poll budget. The
/// first runs work through the backlog, which is how history is backfilled: every title
/// active since 1 January of last year starts out unread.
/// </summary>
public static class AchievementSync
{
    public static readonly TimeSpan RetryAfterFailure = TimeSpan.FromHours(6);

    /// <summary>Unlocks are kept from 1 January of last year: the current and previous year's reviews.</summary>
    public static DateTime HistoryStart(DateTime now) => new(now.Year - 1, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static async Task<int> Sync(
        DatabaseContext context,
        string platform,
        IAchievementReader reader,
        IReadOnlyList<AchievementTitle> titles,
        DateTime now,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var historyStart = HistoryStart(now);
        var syncs = await context.AchievementSyncs
            .Where(sync => sync.Platform == platform)
            .ToDictionaryAsync(sync => sync.TitleId, cancellationToken)
            .ConfigureAwait(false);

        var due = titles
            .Where(title => title.LastActivityAt >= historyStart)
            .Where(title => !syncs.TryGetValue(title.TitleId, out var sync)
                || (sync.Marker != title.Marker && (sync.RetryAfter == null || sync.RetryAfter <= now)))
            .OrderByDescending(title => title.LastActivityAt)
            .ToList();
        if (due.Count == 0)
            return 0;

        var read = 0;
        foreach (var title in due.Take(reader.TitlesPerPoll))
        {
            if (!syncs.TryGetValue(title.TitleId, out var sync))
            {
                sync = new AchievementSyncRecord { Platform = platform, TitleId = title.TitleId };
                context.AchievementSyncs.Add(sync);
            }

            try
            {
                var set = await reader.GetAchievements(title, cancellationToken).ConfigureAwait(false);
                await Store(context, platform, title, set.Unlocks.Where(unlock => unlock.UnlockedAt >= historyStart).ToList(), cancellationToken).ConfigureAwait(false);
                sync.TitleName = title.TitleName;
                sync.AchievementCount = set.Total;
                sync.UnlockedCount = set.Total == null ? null : set.Unlocked;
                sync.AverageCompletion = set.Total == null ? null : set.AverageCompletion;
                sync.Marker = title.Marker;
                sync.SyncedAt = now;
                sync.RetryAfter = null;
                read++;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Reading {Platform} achievements for {Title} ({TitleId}) failed; retrying after {RetryAfter}.",
                    platform, title.TitleName, title.TitleId, now + RetryAfterFailure);
                sync.RetryAfter = now + RetryAfterFailure;
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var remaining = due.Count - read;
        if (remaining > reader.TitlesPerPoll)
            logger.LogInformation("{Platform} achievement backfill: read {Read} titles, {Remaining} still to read in later polls.", platform, read, remaining);

        return read;
    }

    private static async Task Store(DatabaseContext context, string platform, AchievementTitle title, List<AchievementUnlock> unlocks, CancellationToken cancellationToken)
    {
        var existing = await context.AchievementUnlocks
            .Where(unlock => unlock.Platform == platform && unlock.TitleId == title.TitleId)
            .ToDictionaryAsync(unlock => unlock.AchievementId, cancellationToken)
            .ConfigureAwait(false);

        foreach (var unlock in unlocks.DistinctBy(unlock => unlock.AchievementId))
        {
            if (!existing.TryGetValue(unlock.AchievementId, out var record))
            {
                record = new AchievementUnlockRecord { Platform = platform, TitleId = title.TitleId, AchievementId = unlock.AchievementId };
                context.AchievementUnlocks.Add(record);
            }

            // Rarity drifts as more people play, so known unlocks are refreshed too.
            record.TitleName = title.TitleName;
            record.Name = unlock.Name ?? record.Name;
            record.IconUrl = unlock.IconUrl ?? record.IconUrl;
            record.UnlockedAt = unlock.UnlockedAt;
            record.RarityPercent = unlock.RarityPercent ?? record.RarityPercent;
            record.TrophyType = unlock.TrophyType ?? record.TrophyType;
            record.Gamerscore = unlock.Gamerscore ?? record.Gamerscore;
        }
    }
}
