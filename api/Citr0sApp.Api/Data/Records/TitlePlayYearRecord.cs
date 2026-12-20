namespace Citr0sApp.Api.Data.Records;

/// <summary>
/// A title the platform reported as played during a (UTC) year. Lets the year in review list a
/// year's games, and their genres, without hourly playtime. A row is added the first time a poll
/// sees the title's last-played time in that year; later plays in the year only move LastPlayedAt.
/// </summary>
public class TitlePlayYearRecord
{
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public int Year { get; set; }
    public DateTime LastPlayedAt { get; set; }
}
