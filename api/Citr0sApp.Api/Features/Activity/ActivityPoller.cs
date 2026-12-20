using Citr0sApp.Api.Data;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Polls every configured platform on a fixed interval, records playtime snapshots and
/// refreshes the in-memory feed. A failing platform keeps serving its last good entries.
/// </summary>
public sealed class ActivityPoller : BackgroundService
{
    private const int DefaultIntervalMinutes = 10;

    private readonly IReadOnlyList<IActivityProvider> _providers;
    private readonly ActivityFeedCache _cache;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ActivityPoller> _logger;
    private readonly TimeProvider _timeProvider;

    public ActivityPoller(
        IEnumerable<IActivityProvider> providers,
        ActivityFeedCache cache,
        IServiceScopeFactory scopeFactory,
        ILogger<ActivityPoller> logger,
        TimeProvider timeProvider)
    {
        _providers = providers.ToList();
        _cache = cache;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _timeProvider = timeProvider;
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
    }

    private async Task PollProvider(IActivityProvider provider, CancellationToken cancellationToken)
    {
        List<ActivityEntry> entries;
        try
        {
            entries = await provider.GetRecentActivity(cancellationToken).ConfigureAwait(false);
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
            await store.Record(entries, now, cancellationToken).ConfigureAwait(false);
            await store.FillDerivedRecentMinutes(entries, now, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Recording {Platform} playtime snapshots failed.", provider.Platform);
        }

        _cache.Update(provider.Platform, entries, now);
    }
}
