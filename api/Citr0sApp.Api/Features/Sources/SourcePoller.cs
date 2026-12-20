using Citr0sApp.Api.Core.Types;
using Citr0sApp.Api.Features.Activity;
using Citr0sApp.Api.Features.SteamApi;
using Citr0sApp.Api.Features.UptimeKuma;

namespace Citr0sApp.Api.Features.Sources;

/// <summary>
/// Reads the dashboard's other outside sources (the Steam profile, its decoration and library
/// stats, and Uptime Kuma) on the activity poll's interval and saves each good reply. A failed
/// read keeps the last good one.
/// </summary>
public sealed class SourcePoller : BackgroundService
{
    private readonly SourceSnapshots _snapshots;
    private readonly SteamApiService _steam;
    private readonly UptimeKumaService _uptimeKuma;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SourcePoller> _logger;

    public SourcePoller(SourceSnapshots snapshots, SteamApiService steam, UptimeKumaService uptimeKuma, TimeProvider timeProvider, ILogger<SourcePoller> logger)
    {
        _snapshots = snapshots;
        _steam = steam;
        _uptimeKuma = uptimeKuma;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(ActivityPoller.GetInterval(), _timeProvider);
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
        if (SteamAccount.IsConfigured)
        {
            var steamId = SteamAccount.Id!;
            await Refresh(SourceKeys.SteamProfile(steamId), () => _steam.GetUserProfile(steamId), cancellationToken).ConfigureAwait(false);
            await Refresh(SourceKeys.SteamDecoration(steamId), () => _steam.GetUserProfileDecoration(steamId), cancellationToken).ConfigureAwait(false);
            await Refresh(SourceKeys.SteamStats(steamId), () => _steam.GetOwnedGameStats(steamId), cancellationToken).ConfigureAwait(false);
        }

        if (_uptimeKuma.IsConfigured)
            await Refresh(SourceKeys.UptimeKumaStatus, () => _uptimeKuma.Fetch(cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    private async Task Refresh<T>(string key, Func<Task<T?>> read, CancellationToken cancellationToken) where T : class
    {
        try
        {
            var value = await read().ConfigureAwait(false);
            if (value == null || value is CommunicationResponse { HasError: true })
            {
                var reason = (value as CommunicationResponse)?.Error?.TechnicalMessage ?? "no reply";
                _logger.LogWarning("Reading {Source} failed ({Reason}); serving the last good copy.", key, reason);
                return;
            }

            await _snapshots.Save(key, value, _timeProvider.GetUtcNow().UtcDateTime, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Reading {Source} failed; serving the last good copy.", key);
        }
    }
}
