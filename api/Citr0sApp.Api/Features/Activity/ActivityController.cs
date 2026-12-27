using Citr0sApp.Api.Core.Types;
using Citr0sApp.Api.Features.Activity.Types;
using Microsoft.AspNetCore.Mvc;

namespace Citr0sApp.Api.Features.Activity;

[ApiController]
[Route("api/activity")]
public class ActivityController : ControllerBase
{
    private readonly ActivityFeedCache _cache;

    public ActivityController(ActivityFeedCache cache)
    {
        _cache = cache;
    }

    [HttpGet]
    public ActionResult<ActivityFeedResponse> GetActivity()
    {
        return Ok(_cache.GetFeed());
    }

    /// <summary>One platform's recently played games, with achievement progress and community figures.</summary>
    [HttpGet("{platform}")]
    public async Task<ActionResult<RecentGamesResponse>> GetRecentGames(string platform, [FromServices] RecentGames recentGames, CancellationToken cancellationToken)
    {
        var response = await recentGames.Get(platform.ToLowerInvariant(), cancellationToken);
        if (response != null)
            return Ok(response);

        var notFound = new RecentGamesResponse { Platform = platform };
        notFound.AddError(new Error
        {
            Code = ErrorCode.ThirdPartyApiError,
            UserMessage = "There is no recent activity for this platform.",
            TechnicalMessage = $"The platform '{platform}' is unknown or has not been polled yet."
        });
        return NotFound(notFound);
    }
}
