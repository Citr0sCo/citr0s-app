namespace Citr0sApp.Api.Data.Records;

/// <summary>Name, cover, artwork and genres of a title played recently enough for the year in review.</summary>
public class GameTitleRecord
{
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }

    /// <summary>Wide artwork for backgrounds: from the platform's list (Steam, PSN) or the store lookup (Xbox).</summary>
    public string? ArtUrl { get; set; }

    /// <summary>Genres as the platform or its store names them, separated by '|'. Null until looked up.</summary>
    public string? Genres { get; set; }

    /// <summary>When a store lookup (genres, and Xbox artwork) last ran, successful or not; lookups that found nothing are retried weekly.</summary>
    public DateTime? GenresCheckedAt { get; set; }
    /// <summary>Steam only: the average owner's lifetime minutes in the game, from SteamSpy. Null when unknown.</summary>
    public int? CommunityAverageMinutes { get; set; }
    /// <summary>Steam only: the median owner's lifetime minutes in the game, from SteamSpy.</summary>
    public int? CommunityMedianMinutes { get; set; }
    /// <summary>When SteamSpy was last asked; figures are refreshed monthly.</summary>
    public DateTime? CommunityCheckedAt { get; set; }

    /// <summary>The matching IGDB game; for Nintendo it also supplies the artwork and genres. Null when none matched.</summary>
    public long? IgdbId { get; set; }
    /// <summary>IGDB players' time to beat the main story, in minutes.</summary>
    public int? TimeToBeatMainMinutes { get; set; }
    /// <summary>IGDB players' time to beat the game with extras, in minutes.</summary>
    public int? TimeToBeatExtrasMinutes { get; set; }
    /// <summary>IGDB players' time to finish everything, in minutes.</summary>
    public int? TimeToBeatCompletionistMinutes { get; set; }
    /// <summary>How many IGDB players' times the figures come from.</summary>
    public int? TimeToBeatSubmissions { get; set; }
    /// <summary>When the game first came out, anywhere, from IGDB.</summary>
    public DateOnly? ReleaseDate { get; set; }
    /// <summary>IGDB's rating out of 100, from critics and players together.</summary>
    public int? IgdbRating { get; set; }
    /// <summary>How many ratings IGDB's rating comes from.</summary>
    public int? IgdbRatingCount { get; set; }
    /// <summary>When IGDB was last asked; matches are refreshed monthly, misses retried weekly.</summary>
    public DateTime? IgdbCheckedAt { get; set; }

    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }
}
