using Citr0sApp.Api.Core.Types;
using Citr0sApp.Api.Features.Sources;
using Citr0sApp.Api.Features.SteamApi.Types;
using Microsoft.AspNetCore.Mvc;

namespace Citr0sApp.Api.Features.SteamApi;

/// <summary>Serves the configured Steam account's profile, decoration and library stats as last polled; never calls Steam.</summary>
[ApiController]
[Route("api/steam")]
public class SteamApiController : ControllerBase
{
    private readonly SourceSnapshots _snapshots;

    public SteamApiController(SourceSnapshots snapshots)
    {
        _snapshots = snapshots;
    }

    [HttpGet("{steamId}")]
    public Task<ActionResult<SteamUserProfileResponse>> GetUserProfile(string steamId, CancellationToken cancellationToken) =>
        Serve<SteamUserProfileResponse>(steamId, SourceKeys.SteamProfile, cancellationToken);

    [HttpGet("{steamId}/decoration")]
    public Task<ActionResult<SteamUserProfileDecorationResponse>> GetUserProfileDecoration(string steamId, CancellationToken cancellationToken) =>
        Serve<SteamUserProfileDecorationResponse>(steamId, SourceKeys.SteamDecoration, cancellationToken);

    [HttpGet("{steamId}/stats")]
    public Task<ActionResult<SteamUserOwnedGameStatsResponse>> GetOwnedGameStats(string steamId, CancellationToken cancellationToken) =>
        Serve<SteamUserOwnedGameStatsResponse>(steamId, SourceKeys.SteamStats, cancellationToken);

    private async Task<ActionResult<T>> Serve<T>(string steamId, Func<string, string> key, CancellationToken cancellationToken) where T : CommunicationResponse, new()
    {
        var saved = steamId == SteamAccount.Id ? await _snapshots.Get<T>(key(steamId), cancellationToken) : null;
        if (saved != null)
            return Ok(saved);

        var notFound = new T();
        notFound.AddError(new Error
        {
            Code = ErrorCode.ThirdPartyApiError,
            UserMessage = "This Steam account's details are not available.",
            TechnicalMessage = steamId == SteamAccount.Id
                ? "Steam has not been read successfully yet."
                : $"Only the configured Steam account is served, not '{steamId}'."
        });
        return NotFound(notFound);
    }
}
