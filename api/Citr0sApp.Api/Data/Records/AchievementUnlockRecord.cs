namespace Citr0sApp.Api.Data.Records;

/// <summary>An achievement (Steam, Xbox) or trophy (PSN) the owner unlocked.</summary>
public class AchievementUnlockRecord
{
    public long Id { get; set; }
    public string Platform { get; set; } = string.Empty;

    /// <summary>The platform's achievement-set ID: Steam app ID, Xbox title ID or PSN npCommunicationId.</summary>
    public string TitleId { get; set; } = string.Empty;

    public string TitleName { get; set; } = string.Empty;
    public string AchievementId { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? IconUrl { get; set; }
    public DateTime UnlockedAt { get; set; }

    /// <summary>Share of players who unlocked it, 0-100, when the platform reports it.</summary>
    public double? RarityPercent { get; set; }

    /// <summary>PSN trophy type: platinum, gold, silver or bronze.</summary>
    public string? TrophyType { get; set; }

    public int? Gamerscore { get; set; }
}
