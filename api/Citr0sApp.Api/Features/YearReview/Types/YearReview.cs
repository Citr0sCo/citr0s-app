using Citr0sApp.Api.Features.Activity.Types;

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

    /// <summary>The year's games and unlocks against other players. Null when nothing can be compared.</summary>
    public CommunitySummary? Community { get; set; }
}

/// <summary>
/// How the owner compares with other players. Completion comes from the platforms' global unlock
/// rates (Steam, Xbox, PlayStation); playtime from SteamSpy's estimates, for Steam games only.
/// </summary>
public class CommunitySummary
{
    /// <summary>The year's games with a comparison, in the order of <see cref="GameSummary.Games"/>.</summary>
    public List<CommunityGame> Games { get; set; } = new();
    /// <summary>Games played in the year with a completion comparison.</summary>
    public int CompletionCompared { get; set; }
    /// <summary>Of those, the games where the owner has unlocked more than the average player.</summary>
    public int CompletionAboveAverage { get; set; }
    /// <summary>Steam games played in the year with a lifetime playtime comparison.</summary>
    public int PlaytimeCompared { get; set; }
    /// <summary>Of those, the games the owner has played for longer than the average owner.</summary>
    public int PlaytimeAboveAverage { get; set; }
    /// <summary>The year's unlocks whose global rate is known.</summary>
    public int UnlocksWithRarity { get; set; }
    /// <summary>The year's unlocks that fewer than <see cref="RareBelowPercent"/>% of players have.</summary>
    public int RareUnlocks { get; set; }
    public double RareBelowPercent { get; set; }
    /// <summary>On average, the share of players who have each of the year's unlocks, 0-100.</summary>
    public double? AverageUnlockRarity { get; set; }
}

public class CommunityGame
{
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string? ArtUrl { get; set; }
    /// <summary>Achievements the owner has unlocked, ever, of <see cref="AchievementCount"/>; null without a completion comparison.</summary>
    public int? Unlocked { get; set; }
    public int? AchievementCount { get; set; }
    /// <summary>The owner's share of the set, 0-100.</summary>
    public double? Completion { get; set; }
    /// <summary>The average player's share of the set, 0-100.</summary>
    public double? AverageCompletion { get; set; }
    /// <summary>The owner's lifetime minutes on any platform; null when it reports none.</summary>
    public int? LifetimeMinutes { get; set; }
    /// <summary>The average Steam owner's lifetime minutes; null without a playtime comparison.</summary>
    public int? AverageMinutes { get; set; }
    /// <summary>The median Steam owner's lifetime minutes, when known.</summary>
    public int? MedianMinutes { get; set; }
    /// <summary>How long IGDB's players take to beat it, for a game with lifetime minutes but no average to set them against.</summary>
    public TimeToBeat? TimeToBeat { get; set; }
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

    /// <summary>When the year's games came out; null when no game's release date is known.</summary>
    public ReleaseSummary? Releases { get; set; }
}

public class ReleaseSummary
{
    /// <summary>The year's games whose release date is known; the other figures cover only these.</summary>
    public int GamesDated { get; set; }

    /// <summary>Games that came out in the reviewed year.</summary>
    public int ReleasedThisYear { get; set; }

    /// <summary>The middle release year of the dated games (the later one of two middles).</summary>
    public int MedianYear { get; set; }

    public ReleasedGame Oldest { get; set; } = new();
}

public class ReleasedGame
{
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public DateOnly ReleaseDate { get; set; }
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

    /// <summary>When the game first came out, from IGDB; null when unknown.</summary>
    public DateOnly? ReleaseDate { get; set; }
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

    /// <summary>The month's minutes per platform, most played first.</summary>
    public List<PlatformMinutes> Platforms { get; set; } = new();

    /// <summary>Every day of the month, with the day's minutes per platform.</summary>
    public List<MonthDayMinutes> Days { get; set; } = new();
}

public class MonthDayMinutes
{
    /// <summary>Day of the month, 1-based.</summary>
    public int Day { get; set; }

    public int Minutes { get; set; }

    /// <summary>The day's minutes per platform, most played first.</summary>
    public List<PlatformMinutes> Platforms { get; set; } = new();
}

public class WeekdayMinutes
{
    /// <summary>Monday first.</summary>
    public DayOfWeek Day { get; set; }

    public int Minutes { get; set; }

    /// <summary>The day's minutes per platform, most played first.</summary>
    public List<PlatformMinutes> Platforms { get; set; } = new();
}

public class TimeOfDayMinutes
{
    public string Label { get; set; } = string.Empty;
    public int FromHour { get; set; }
    public int ToHour { get; set; }
    public int Minutes { get; set; }

    /// <summary>The slot's minutes per platform, most played first.</summary>
    public List<PlatformMinutes> Platforms { get; set; } = new();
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
