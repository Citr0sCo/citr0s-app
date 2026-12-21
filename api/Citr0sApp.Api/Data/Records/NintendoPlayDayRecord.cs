namespace Citr0sApp.Api.Data.Records;

/// <summary>
/// One game's minutes on one day, as Nintendo's Parental Controls daily summary reports them.
/// Nintendo only reports days, so these add up to the game's playtime since tracking began.
/// </summary>
public class NintendoPlayDayRecord
{
    public string TitleId { get; set; } = string.Empty;

    /// <summary>The console's local date.</summary>
    public DateOnly Date { get; set; }

    public int Minutes { get; set; }

    /// <summary>The console's UTC offset on that day.</summary>
    public int UtcOffsetSeconds { get; set; }

    /// <summary>When a poll first saw this day's minutes go up: the best "last played" time Nintendo allows.</summary>
    public DateTime? LastIncreasedAt { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string? SmallImageUrl { get; set; }
    public string? StoreUrl { get; set; }
}
