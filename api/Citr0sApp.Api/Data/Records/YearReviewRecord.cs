namespace Citr0sApp.Api.Data.Records;

/// <summary>A year's review, saved as JSON before the detailed rows it was built from are cleaned up.</summary>
public class YearReviewRecord
{
    public int Year { get; set; }
    public string Json { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; }
}
