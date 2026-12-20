namespace Citr0sApp.Api.Data.Records;

/// <summary>Which progress marker a title's unlocks were last read at, so unchanged titles are not read again.</summary>
public class AchievementSyncRecord
{
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public string Marker { get; set; } = string.Empty;
    public DateTime SyncedAt { get; set; }

    /// <summary>Set after a failed read; the title is skipped until then so it cannot use up every poll's budget.</summary>
    public DateTime? RetryAfter { get; set; }

    /// <summary>The set's name, to match PSN trophy sets (NPWR...) to games (PPSA...).</summary>
    public string? TitleName { get; set; }
    /// <summary>Achievements in the set; null until read or when the platform did not say.</summary>
    public int? AchievementCount { get; set; }
    /// <summary>Achievements the owner had unlocked, ever, at the last read.</summary>
    public int? UnlockedCount { get; set; }
    /// <summary>How much of the set the average player unlocks, 0-100, at the last read.</summary>
    public double? AverageCompletion { get; set; }
}
