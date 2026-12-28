using Citr0sApp.Api.Data;
using Citr0sApp.Api.Features.YearReview;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Polls every configured platform on a fixed interval, records playtime snapshots and hourly
/// playtime, and refreshes the in-memory feed. A failing platform keeps serving its last good
/// entries. After each round it looks up a few missing genres, and once a day prunes old rows.
/// </summary>
public sealed class ActivityPoller : BackgroundService
{
    private const int DefaultIntervalMinutes = 10;

    private readonly IReadOnlyList<IActivityProvider> _providers;
    private readonly ActivityFeedCache _cache;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ActivityPoller> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly GenreLookup _genreLookup;
    private readonly CommunityPlaytimeLookup _communityPlaytime;
    private readonly IgdbLookup _igdb;
    private readonly YearReviewSettings _yearReviewSettings;
    private DateTime? _lastPrunedAt;

    public ActivityPoller(
        IEnumerable<IActivityProvider> providers,
        ActivityFeedCache cache,
        IServiceScopeFactory scopeFactory,
        ILogger<ActivityPoller> logger,
        TimeProvider timeProvider,
        GenreLookup genreLookup,
        CommunityPlaytimeLookup communityPlaytime,
        IgdbLookup igdb,
        YearReviewSettings yearReviewSettings)
    {
        _providers = providers.ToList();
        _cache = cache;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _timeProvider = timeProvider;
        _genreLookup = genreLookup;
        _communityPlaytime = communityPlaytime;
        _igdb = igdb;
        _yearReviewSettings = yearReviewSettings;
    }

    public static TimeSpan GetInterval()
    {
        var configured = Environment.GetEnvironmentVariable("ASPNETCORE_ACTIVITY_POLL_MINUTES");
        var minutes = int.TryParse(configured, out var parsed) && parsed >= 1 ? parsed : DefaultIntervalMinutes;
        return TimeSpan.FromMinutes(minutes);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        foreach (var provider in _providers.Where(provider => !provider.IsConfigured))
            _logger.LogWarning("Activity provider {Platform} is not configured and will be skipped.", provider.Platform);

        using var timer = new PeriodicTimer(GetInterval(), _timeProvider);
        try
        {
            await PollOnce(stoppingToken).ConfigureAwait(false);

            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
                await PollOnce(stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    public async Task PollOnce(CancellationToken cancellationToken)
    {
        foreach (var provider in _providers.Where(provider => provider.IsConfigured))
            await PollProvider(provider, cancellationToken).ConfigureAwait(false);

        await Maintain(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Genre and community lookups and pruning only support the year in review: failures are logged and never stop polling.</summary>
    private async Task Maintain(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

            await _genreLookup.FillMissing(context, now, cancellationToken).ConfigureAwait(false);
            await _communityPlaytime.FillMissing(context, now, cancellationToken).ConfigureAwait(false);
            await _igdb.FillMissing(context, now, cancellationToken).ConfigureAwait(false);

            if (_lastPrunedAt == null || now - _lastPrunedAt >= TimeSpan.FromDays(1))
            {
                // Before cleanup, which removes the snapshots this reads.
                var restored = await LostPlaytime.Restore(context, cancellationToken).ConfigureAwait(false);
                if (restored.Count > 0)
                    _logger.LogInformation("Restored playtime missing from the hourly records: {Restored}.",
                        string.Join(", ", restored.Select(item => $"{item.Title} ({item.Platform}) {item.Minutes} min")));

                // A year's review is saved before cleanup removes any of the rows it is built from.
                var savedYears = await new YearReviews(context, _yearReviewSettings)
                    .SaveYearsBeforePruning(now - ActivityRetention.HourRetention, AchievementSync.HistoryStart(now), now, cancellationToken)
                    .ConfigureAwait(false);
                if (savedYears.Count > 0)
                    _logger.LogInformation("Saved the year in review for {Years} before cleaning up its detailed data.", string.Join(", ", savedYears));

                var pruned = await ActivityRetention.Prune(context, now, cancellationToken).ConfigureAwait(false);
                _lastPrunedAt = now;
                if (pruned.Snapshots + pruned.Hours + pruned.Titles + pruned.Unlocks + pruned.PlayYears > 0)
                    _logger.LogInformation("Pruned {Snapshots} old snapshots, {Hours} hourly playtime rows, {Titles} titles, {Unlocks} unlocks and {PlayYears} played-in-year rows.",
                        pruned.Snapshots, pruned.Hours, pruned.Titles, pruned.Unlocks, pruned.PlayYears);
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Activity maintenance (genre lookups, pruning) failed; it is retried after the next poll.");
        }
    }

    private async Task PollProvider(IActivityProvider provider, CancellationToken cancellationToken)
    {
        ActivityPollResult result;
        try
        {
            result = await provider.Poll(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Polling {Platform} activity failed; serving the last good entries.", provider.Platform);
            _cache.MarkFailure(provider.Platform);
            return;
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        // Snapshot storage only feeds derived metrics: if it fails, still publish the live entries.
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var store = new PlaytimeSnapshotStore(scope.ServiceProvider.GetRequiredService<DatabaseContext>());
            // The feed reaches back past two weeks; older games have no recent playtime to record or derive.
            var windowStart = now - RecentPlaytimeCalculator.Window;
            var recentEntries = result.Entries.Where(entry => entry.LastPlayed >= windowStart).ToList();
            await store.Record(result.Played.Count > 0 ? result.Played : recentEntries, now, cancellationToken).ConfigureAwait(false);
            await store.RecordStartingTotals(provider.Platform, result.KnownTotals, now, cancellationToken).ConfigureAwait(false);
            await store.RecordTitles(result.Titles, now, cancellationToken).ConfigureAwait(false);
            await store.FillDerivedRecentMinutes(recentEntries, now, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Recording {Platform} playtime snapshots failed.", provider.Platform);
        }

        // The saved profile only fills a gap: if the database fails, the live result is still published.
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var profiles = new PlatformProfileStore(scope.ServiceProvider.GetRequiredService<DatabaseContext>());
            await profiles.SaveOrRestore(provider.Platform, result, now, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Saving or restoring the {Platform} profile failed.", provider.Platform);
        }

        _cache.Update(provider.Platform, result, now);

        if (provider is IAchievementReader reader && result.AchievementTitles.Count > 0)
            await SyncAchievements(provider.Platform, reader, result.AchievementTitles, now, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Unlocks only feed the year in review: a failure is logged and the feed is unaffected.</summary>
    private async Task SyncAchievements(string platform, IAchievementReader reader, List<AchievementTitle> titles, DateTime now, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            await AchievementSync.Sync(context, platform, reader, titles, now, _logger, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Syncing {Platform} achievements failed; it is retried after the next poll.", platform);
        }
    }
}
