namespace Citr0sApp.Api.Features.Activity;

/// <summary>Everything one poll of a platform produced.</summary>
public class ActivityPollResult
{
    /// <summary>The newest titles however long ago they were played, shown in the dashboard feed.</summary>
    public List<ActivityEntry> Entries { get; set; } = new();

    /// <summary>
    /// Every title played in the last two weeks. Playtime history is recorded for all of them, so
    /// the year in review is not limited to the feed. Empty means "the entries played in the last two weeks".
    /// </summary>
    public List<ActivityEntry> Played { get; set; } = new();

    /// <summary>
    /// Every title whose lifetime minutes are known, however long ago it was played. Saved once as
    /// a starting total, so returning to an old game counts from its first minute.
    /// </summary>
    public List<ActivityEntry> KnownTotals { get; set; } = new();

    /// <summary>
    /// Every title played since the start of last year, with the platform's last-played time. Kept
    /// so the year in review can list the games of a year even where no hourly playtime exists.
    /// </summary>
    public List<ActivityEntry> Titles { get; set; } = new();

    /// <summary>Titles with an achievement set, for providers that implement <see cref="IAchievementReader"/>.</summary>
    public List<AchievementTitle> AchievementTitles { get; set; } = new();

    /// <summary>Null when the platform has no profile to link or it could not be read this poll.</summary>
    public PlatformProfile? Profile { get; set; }

    /// <summary>Null when the platform has no library stats or they could not be read this poll.</summary>
    public PlatformLibrary? Library { get; set; }
}

public class PlatformProfile
{
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }

    /// <summary>"online", "away" or "offline"; null when the platform's presence could not be read this poll.</summary>
    public string? Status { get; set; }

    /// <summary>The game the platform reports the account is playing now; null when none or offline.</summary>
    public string? CurrentGame { get; set; }

    /// <summary>
    /// The later of the platform's last-online time and the last time a game was played. Accounts
    /// that appear offline stop updating the former, so the latter keeps this meaningful.
    /// </summary>
    public DateTime? LastOnline { get; set; }
}

public static class PresenceStatus
{
    public const string Online = "online";
    public const string Away = "away";
    public const string Offline = "offline";

    /// <summary>The later of two optional times.</summary>
    public static DateTime? Latest(DateTime? first, DateTime? second)
    {
        if (first == null)
            return second;
        if (second == null)
            return first;
        return first > second ? first : second;
    }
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

    /// <summary>
    /// Nintendo: the console-local day tracking began. Set when the counts above are only what
    /// the dashboard has recorded since then, not the platform's own lifetime figures.
    /// </summary>
    public DateOnly? TrackedSince { get; set; }

    /// <summary>Nintendo: days with any play since tracking began.</summary>
    public int? DaysPlayed { get; set; }
}

public class TrophyCounts
{
    public int Platinum { get; set; }
    public int Gold { get; set; }
    public int Silver { get; set; }
    public int Bronze { get; set; }
}
