using Citr0sApp.Api.Core.Types;

namespace Citr0sApp.Api.Features.YearReview.Types;

public class YearReviewYearsResponse : CommunicationResponse
{
    /// <summary>Years with data, newest first.</summary>
    public List<int> Years { get; set; } = new();

    public int CurrentYear { get; set; }
}

public class YearReviewResponse : CommunicationResponse
{
    public YearReview? Review { get; set; }
}
