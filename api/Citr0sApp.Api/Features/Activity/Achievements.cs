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

/// <summary>A title's achievement set as one read saw it: the owner's unlocks and how the set compares with other players.</summary>
public class AchievementSet
{
    /// <summary>Every unlock the platform listed; the sync keeps those since the history start.</summary>
    public List<AchievementUnlock> Unlocks { get; set; } = new();
    /// <summary>Achievements in the set, unlocked or not; null when the platform did not list the whole set.</summary>
    public int? Total { get; set; }
    /// <summary>Achievements the owner has unlocked, ever.</summary>
    public int Unlocked { get; set; }
    /// <summary>
    /// How much of the set the average player unlocks, 0-100: the mean of every achievement's global
    /// unlock rate (the expected unlocks per player, over the set's size). Null without rates.
    /// </summary>
    public double? AverageCompletion { get; set; }

    /// <summary>The mean of the known rates, or null when none is known.</summary>
    public static double? Mean(IEnumerable<double?> rates)
    {
        var known = rates.OfType<double>().ToList();
        return known.Count == 0 ? null : known.Average();
    }
}

/// <summary>A provider that can read the owner's achievements for one title.</summary>
public interface IAchievementReader
{
    /// <summary>Titles read per poll at most, sized to the platform's rate limits.</summary>
    int TitlesPerPoll { get; }

    /// <summary>Returns a title's achievement set with the owner's unlocks. Throws when the platform cannot be read.</summary>
    Task<AchievementSet> GetAchievements(AchievementTitle title, CancellationToken cancellationToken);
}
