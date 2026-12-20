namespace Citr0sApp.Api.Features.YearReview.Types;

/// <summary>
/// One year's gaming in review. Days, weekdays and hours are in the configured time zone.
/// Playtime only exists from when tracking began; unlocks are backfilled from the platforms.
/// </summary>
public class YearReview
{
    public int Year { get; set; }

    /// <summary>True for the current year: the report keeps changing until it ends.</summary>
    public bool IsPartial { get; set; }

    /// <summary>True when this is the summary saved before the year's detailed data was cleaned up.</summary>
    public bool IsSaved { get; set; }

    public DateTime GeneratedAt { get; set; }
    public string TimeZone { get; set; } = string.Empty;

    /// <summary>Null when no playtime was tracked in this year.</summary>
    public PlaytimeSummary? Playtime { get; set; }

    /// <summary>Null when nothing was unlocked in this year.</summary>
    public AchievementSummary? Achievements { get; set; }

    /// <summary>
    /// Every game played in the year, from hourly playtime, unlocks and the platforms' last-played
    /// dates, so it exists even before hourly playtime does. Null when no game is known.
    /// </summary>
    public GameSummary? Games { get; set; }
}

public class GameSummary
{
    public int GamesPlayed { get; set; }

    /// <summary>Games played per platform, most first.</summary>
    public List<PlatformCount> Platforms { get; set; } = new();

    /// <summary>Most played first (tracked minutes), then most unlocks, then most recently played.</summary>
    public List<PlayedGame> Games { get; set; } = new();

    /// <summary>Genres by how many of the year's games they cover; each game counts once, split between its genres.</summary>
    public List<GenreGames> Genres { get; set; } = new();
}

public class PlayedGame
{
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }

    /// <summary>Wide artwork for backgrounds; the client falls back to ImageUrl.</summary>
    public string? ArtUrl { get; set; }

    public List<string> Genres { get; set; } = new();

    /// <summary>Tracked minutes this year; 0 when no hourly playtime was tracked for it.</summary>
    public int Minutes { get; set; }

    public int Unlocks { get; set; }

    /// <summary>The last play in the year that the platform reported, when known.</summary>
    public DateTime? LastPlayed { get; set; }
}

public class GenreGames
{
    public string Genre { get; set; } = string.Empty;

    /// <summary>Games tagged with this genre.</summary>
    public int Games { get; set; }

    /// <summary>Share of the year's classified games, 0-1.</summary>
    public double Share { get; set; }
}

public class PlaytimeSummary
{
    /// <summary>First local day with tracked playtime; earlier days of the year have none.</summary>
    public DateOnly TrackedFrom { get; set; }

    public int TotalMinutes { get; set; }
    public int GamesPlayed { get; set; }
    public int DaysPlayed { get; set; }
    public DayStreak? LongestStreak { get; set; }
    public DayMinutes? BusiestDay { get; set; }
    public List<PlatformMinutes> Platforms { get; set; } = new();
    public List<GameMinutes> TopGames { get; set; } = new();
    public List<MonthPlaytime> Months { get; set; } = new();
    public List<WeekdayMinutes> Weekdays { get; set; } = new();
    public List<TimeOfDayMinutes> TimesOfDay { get; set; } = new();
    public List<GenreMinutes> Genres { get; set; } = new();
}

public class DayStreak
{
    public int Days { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
}

public class DayMinutes
{
    public DateOnly Date { get; set; }
    public int Minutes { get; set; }
}

public class PlatformMinutes
{
    public string Platform { get; set; } = string.Empty;
    public int Minutes { get; set; }
    public int GamesPlayed { get; set; }
}

public class GameMinutes
{
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }

    /// <summary>Wide artwork for backgrounds; the client falls back to ImageUrl.</summary>
    public string? ArtUrl { get; set; }

    public int Minutes { get; set; }

    /// <summary>Share of the period's total playtime, 0-1.</summary>
    public double Share { get; set; }

    public List<string> Genres { get; set; } = new();
}

public class MonthPlaytime
{
    public int Month { get; set; }
    public int Minutes { get; set; }
    public int GamesPlayed { get; set; }
    public GameMinutes? TopGame { get; set; }
}

public class WeekdayMinutes
{
    /// <summary>Monday first.</summary>
    public DayOfWeek Day { get; set; }

    public int Minutes { get; set; }
}

public class TimeOfDayMinutes
{
    public string Label { get; set; } = string.Empty;
    public int FromHour { get; set; }
    public int ToHour { get; set; }
    public int Minutes { get; set; }
}

public class GenreMinutes
{
    public string Genre { get; set; } = string.Empty;
    public int Minutes { get; set; }
    public double Share { get; set; }
}

public class AchievementSummary
{
    public int Total { get; set; }
    public int DaysWithUnlocks { get; set; }
    public DayCount? BusiestDay { get; set; }
    public List<PlatformCount> Platforms { get; set; } = new();
    public List<MonthCount> Months { get; set; } = new();
    public List<WeekdayCount> Weekdays { get; set; } = new();
    public List<GameCount> TopGames { get; set; } = new();
    public List<RareUnlock> Rarest { get; set; } = new();

    /// <summary>PSN trophies earned this year; null without any.</summary>
    public TrophyTally? Trophies { get; set; }

    /// <summary>Xbox gamerscore earned this year.</summary>
    public int Gamerscore { get; set; }
}

public class DayCount
{
    public DateOnly Date { get; set; }
    public int Count { get; set; }
}

public class PlatformCount
{
    public string Platform { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class MonthCount
{
    public int Month { get; set; }
    public int Count { get; set; }
}

public class WeekdayCount
{
    public DayOfWeek Day { get; set; }
    public int Count { get; set; }
}

public class GameCount
{
    public string Platform { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class RareUnlock
{
    public string Platform { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? IconUrl { get; set; }
    public double RarityPercent { get; set; }
    public string? TrophyType { get; set; }
    public DateTime UnlockedAt { get; set; }
}

public class TrophyTally
{
    public int Platinum { get; set; }
    public int Gold { get; set; }
    public int Silver { get; set; }
    public int Bronze { get; set; }
}
