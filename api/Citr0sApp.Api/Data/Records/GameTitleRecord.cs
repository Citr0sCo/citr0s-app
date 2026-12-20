namespace Citr0sApp.Api.Data.Records;

/// <summary>Name, cover and genres of a title that has been played since tracking began.</summary>
public class GameTitleRecord
{
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }

    /// <summary>Genres as the platform or its store names them, separated by '|'. Null until looked up.</summary>
    public string? Genres { get; set; }

    /// <summary>When a genre lookup last ran, successful or not; lookups that found nothing are retried weekly.</summary>
    public DateTime? GenresCheckedAt { get; set; }

    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }
}
