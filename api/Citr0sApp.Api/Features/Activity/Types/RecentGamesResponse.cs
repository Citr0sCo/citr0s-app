using Citr0sApp.Api.Core.Types;
using Citr0sApp.Api.Data.Records;

namespace Citr0sApp.Api.Features.Activity.Types;

/// <summary>One platform's recently played games, with achievement progress and community figures.</summary>
public class RecentGamesResponse : CommunicationResponse
{
    public string Platform { get; set; } = string.Empty;

    public ActivityPlatformStatus? Status { get; set; }

    /// <summary>Most recently played first.</summary>
    public List<RecentGame> Games { get; set; } = new();
}

public class RecentGame
{
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<string> ImageUrls { get; set; } = new();
    public string? ArtUrl { get; set; }
    public string? StoreUrl { get; set; }
    public DateTime? LastPlayed { get; set; }
    public int? RecentMinutes { get; set; }
    public bool RecentIsPartial { get; set; }
    public int? LifetimeMinutes { get; set; }

    /// <summary>True when LifetimeMinutes is only what the dashboard recorded (Nintendo).</summary>
    public bool LifetimeIsTracked { get; set; }

    /// <summary>Genres as the platform or its store names them; empty until looked up.</summary>
    public List<string> Genres { get; set; } = new();

    /// <summary>Null until the title's achievement set has been read, or when it has none.</summary>
    public GameAchievements? Achievements { get; set; }

    /// <summary>Steam only: how long owners play the game, from SteamSpy. Null when unknown.</summary>
    public CommunityPlaytime? Community { get; set; }

    /// <summary>How long IGDB's players take to beat the game. Null when unknown.</summary>
    public TimeToBeat? TimeToBeat { get; set; }

    /// <summary>When the game first came out, from IGDB ("yyyy-MM-dd").</summary>
    public DateOnly? ReleaseDate { get; set; }

    /// <summary>IGDB's rating out of 100 and how many ratings it comes from; null when unrated.</summary>
    public int? Rating { get; set; }
    public int? RatingCount { get; set; }
}

public class GameAchievements
{
    public int Unlocked { get; set; }
    public int Total { get; set; }

    /// <summary>The share of the set unlocked, 0-100.</summary>
    public double Completion { get; set; }

    /// <summary>How much of the set the average player unlocks, 0-100, when the platform reports unlock rates.</summary>
    public double? AverageCompletion { get; set; }

    /// <summary>When the set was last read.</summary>
    public DateTime SyncedAt { get; set; }

    /// <summary>The newest unlocks, newest first. Only unlocks since 1 January of last year are kept.</summary>
    public List<RecentUnlock> LatestUnlocks { get; set; } = new();

    /// <summary>The kept unlock the fewest players have, when the platform reports rarity.</summary>
    public RecentUnlock? RarestUnlock { get; set; }
}

public class RecentUnlock
{
    public string? Name { get; set; }
    public string? IconUrl { get; set; }
    public DateTime UnlockedAt { get; set; }

    /// <summary>Share of players who have it, 0-100.</summary>
    public double? RarityPercent { get; set; }

    /// <summary>PSN only: platinum, gold, silver or bronze.</summary>
    public string? TrophyType { get; set; }

    /// <summary>Xbox only.</summary>
    public int? Gamerscore { get; set; }
}

/// <summary>IGDB players' times, in minutes; each is null when no one reported it.</summary>
public class TimeToBeat
{
    public int? MainMinutes { get; set; }
    public int? ExtrasMinutes { get; set; }
    public int? CompletionistMinutes { get; set; }
    public int Submissions { get; set; }

    /// <summary>
    /// How much longer a smaller goal may take than a larger one. The times come from a handful of
    /// different players, so small differences are chance; more than this and one of them is wrong.
    /// </summary>
    private const double Tolerance = 1.25;

    /// <summary>The title's times; null when it has none, or when they contradict each other.</summary>
    public static TimeToBeat? From(GameTitleRecord? title)
    {
        if (title == null)
            return null;

        var (main, extras, completionist) = (title.TimeToBeatMainMinutes, title.TimeToBeatExtrasMinutes, title.TimeToBeatCompletionistMinutes);
        if ((main ?? extras ?? completionist) == null || Contradicts(main, extras) || Contradicts(main, completionist) || Contradicts(extras, completionist))
            return null;

        return new TimeToBeat
        {
            MainMinutes = main,
            ExtrasMinutes = extras,
            CompletionistMinutes = completionist,
            Submissions = title.TimeToBeatSubmissions ?? 0
        };
    }

    private static bool Contradicts(int? smallerGoal, int? largerGoal) => smallerGoal > largerGoal * Tolerance;
}

public class CommunityPlaytime
{
    public int AverageMinutes { get; set; }
    public int? MedianMinutes { get; set; }
}
