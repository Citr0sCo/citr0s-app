namespace Citr0sApp.Api.Features.Activity;

public static class ActivityPlatform
{
    public const string Steam = "steam";
    public const string Psn = "psn";
    public const string Xbox = "xbox";
    public const string Nintendo = "nintendo";
}

/// <summary>A recently played title as a platform provider reports it.</summary>
public class ActivityEntry
{
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;

    /// <summary>Cover images in preference order; the client falls back through them.</summary>
    public List<string> ImageUrls { get; set; } = new();

    public string? StoreUrl { get; set; }
    public DateTime? LastPlayed { get; set; }

    /// <summary>Minutes in the last two weeks, or null when the platform does not report it.</summary>
    public int? RecentMinutes { get; set; }

    /// <summary>Lifetime minutes, or null when the platform does not report it for this title.</summary>
    public int? LifetimeMinutes { get; set; }

    /// <summary>
    /// True when the platform has no lifetime figure, so LifetimeMinutes is only what the
    /// dashboard has recorded since it began tracking (Nintendo).
    /// </summary>
    public bool LifetimeIsTracked { get; set; }

    /// <summary>True when RecentMinutes was derived from less than two weeks of snapshots.</summary>
    public bool RecentIsPartial { get; set; }

    /// <summary>Wide artwork for backgrounds, when the platform's own list has it. Not sent to the client.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ArtUrl { get; set; }

    /// <summary>Genres as the platform names them, when the poll already returns them (PSN). Not sent to the client.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public List<string>? Genres { get; set; }
}
