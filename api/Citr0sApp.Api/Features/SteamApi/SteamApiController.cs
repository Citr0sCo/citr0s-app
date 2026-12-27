using Citr0sApp.Api.Core.Types;
using Citr0sApp.Api.Features.Sources;
using Citr0sApp.Api.Features.SteamApi.Types;
using Microsoft.AspNetCore.Mvc;

namespace Citr0sApp.Api.Features.SteamApi;

/// <summary>
/// Serves the configured Steam account's (ASPNETCORE_STEAM_ID) profile, decoration and library
/// stats as last polled; never calls Steam.
/// </summary>
[ApiController]
[Route("api/steam")]
public class SteamApiController : ControllerBase
{
    private readonly SourceSnapshots _snapshots;

    public SteamApiController(SourceSnapshots snapshots)
    {
        _snapshots = snapshots;
    }

    [HttpGet("profile")]
    public Task<ActionResult<SteamUserProfileResponse>> GetUserProfile(CancellationToken cancellationToken) =>
        Serve<SteamUserProfileResponse>(SourceKeys.SteamProfile, cancellationToken);

    [HttpGet("decoration")]
    public Task<ActionResult<SteamUserProfileDecorationResponse>> GetUserProfileDecoration(CancellationToken cancellationToken) =>
        Serve<SteamUserProfileDecorationResponse>(SourceKeys.SteamDecoration, cancellationToken);

    [HttpGet("stats")]
    public Task<ActionResult<SteamUserOwnedGameStatsResponse>> GetOwnedGameStats(CancellationToken cancellationToken) =>
        Serve<SteamUserOwnedGameStatsResponse>(SourceKeys.SteamStats, cancellationToken);

    private async Task<ActionResult<T>> Serve<T>(Func<string, string> key, CancellationToken cancellationToken) where T : CommunicationResponse, new()
    {
        var steamId = SteamAccount.Id;
        var saved = steamId != null ? await _snapshots.Get<T>(key(steamId), cancellationToken) : null;
        if (saved != null)
            return Ok(saved);

        var notFound = new T();
        notFound.AddError(new Error
        {
            Code = ErrorCode.ThirdPartyApiError,
            UserMessage = "Steam details are not available.",
            TechnicalMessage = SteamAccount.IsConfigured
                ? "Steam has not been read successfully yet."
                : "Steam is not configured: set ASPNETCORE_STEAM_API_KEY and ASPNETCORE_STEAM_ID."
        });
        return NotFound(notFound);
    }
}
