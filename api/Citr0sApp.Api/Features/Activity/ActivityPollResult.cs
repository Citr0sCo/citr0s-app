namespace Citr0sApp.Api.Features.Activity;

/// <summary>Everything one poll of a platform produced.</summary>
public class ActivityPollResult
{
    public List<ActivityEntry> Entries { get; set; } = new();

    /// <summary>Null when the platform has no profile to link or it could not be read this poll.</summary>
    public PlatformProfile? Profile { get; set; }

    /// <summary>Null when the platform has no library stats or they could not be read this poll.</summary>
    public PlatformLibrary? Library { get; set; }
}

public class PlatformProfile
{
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
}

/// <summary>
/// Collection stats a console platform can report. Consoles expose played titles only, never
/// owned ones, so there is no "owned" count. Fields a platform cannot report stay null.
/// </summary>
public class PlatformLibrary
{
    public int PlayedCount { get; set; }

    /// <summary>Titles played in the last two weeks.</summary>
    public int RecentlyActiveCount { get; set; }

    /// <summary>PSN: summed play duration of all PS4/PS5 titles.</summary>
    public int? TotalPlaytimeMinutes { get; set; }

    public int? Gamerscore { get; set; }
    public int? AchievementsUnlocked { get; set; }

    public int? TrophyLevel { get; set; }
    public TrophyCounts? Trophies { get; set; }
}

public class TrophyCounts
{
    public int Platinum { get; set; }
    public int Gold { get; set; }
    public int Silver { get; set; }
    public int Bronze { get; set; }
}
