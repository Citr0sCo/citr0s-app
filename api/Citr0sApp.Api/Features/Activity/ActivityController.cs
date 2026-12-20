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
}
