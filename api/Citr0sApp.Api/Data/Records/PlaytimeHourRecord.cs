namespace Citr0sApp.Api.Data.Records;

/// <summary>
/// Minutes a title was played within one UTC hour, derived from the difference between two
/// playtime snapshots. Feeds the year in review; rows are kept for about 13 months.
/// </summary>
public class PlaytimeHourRecord
{
    public long Id { get; set; }
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;

    /// <summary>Start of the UTC hour.</summary>
    public DateTime HourStart { get; set; }

    /// <summary>Fractional, because a snapshot change is spread over the hours it spans.</summary>
    public double Minutes { get; set; }
}
