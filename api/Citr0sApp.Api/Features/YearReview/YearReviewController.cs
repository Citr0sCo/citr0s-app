using Citr0sApp.Api.Core.Types;
using Citr0sApp.Api.Features.YearReview.Types;
using Microsoft.AspNetCore.Mvc;

namespace Citr0sApp.Api.Features.YearReview;

[ApiController]
[Route("api/year-review")]
public class YearReviewController : ControllerBase
{
    private readonly YearReviews _reviews;
    private readonly YearReviewSettings _settings;
    private readonly TimeProvider _timeProvider;

    public YearReviewController(YearReviews reviews, YearReviewSettings settings, TimeProvider timeProvider)
    {
        _reviews = reviews;
        _settings = settings;
        _timeProvider = timeProvider;
    }

    [HttpGet]
    public async Task<ActionResult<YearReviewYearsResponse>> GetYears(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        return Ok(new YearReviewYearsResponse
        {
            Years = await _reviews.GetYears(cancellationToken),
            CurrentYear = TimeZoneInfo.ConvertTimeFromUtc(now, _settings.TimeZone).Year
        });
    }

    [HttpGet("{year:int}")]
    public async Task<ActionResult<YearReviewResponse>> GetYear(int year, CancellationToken cancellationToken)
    {
        var review = await _reviews.Get(year, _timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
        if (review != null)
            return Ok(new YearReviewResponse { Review = review });

        var response = new YearReviewResponse();
        response.AddError(new Error
        {
            Code = ErrorCode.DatabaseError,
            UserMessage = $"There is no gaming data for {year}.",
            TechnicalMessage = $"No playtime, unlocks or saved review exist for {year}."
        });
        return NotFound(response);
    }
}
