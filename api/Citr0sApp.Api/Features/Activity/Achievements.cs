namespace Citr0sApp.Api.Features.Activity;

/// <summary>A title that has an achievement set, as a poll lists it.</summary>
public class AchievementTitle
{
    public string TitleId { get; set; } = string.Empty;
    public string TitleName { get; set; } = string.Empty;

    /// <summary>Changes whenever the owner's progress may have changed (an unlock count, a timestamp, playtime).</summary>
    public string Marker { get; set; } = string.Empty;

    /// <summary>When the title was last played or its progress last changed; titles idle since before the backfill start are skipped.</summary>
    public DateTime LastActivityAt { get; set; }

    /// <summary>PSN only: "trophy" (PS4) or "trophy2" (PS5).</summary>
    public string? ServiceName { get; set; }
}

public class AchievementUnlock
{
    public string AchievementId { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? IconUrl { get; set; }
    public DateTime UnlockedAt { get; set; }
    public double? RarityPercent { get; set; }
    public string? TrophyType { get; set; }
    public int? Gamerscore { get; set; }
}

/// <summary>A provider that can read the owner's unlocks for one title.</summary>
public interface IAchievementReader
{
    /// <summary>Titles read per poll at most, sized to the platform's rate limits.</summary>
    int TitlesPerPoll { get; }

    /// <summary>Returns the unlocked achievements of a title. Throws when the platform cannot be read.</summary>
    Task<List<AchievementUnlock>> GetUnlocks(AchievementTitle title, CancellationToken cancellationToken);
}
