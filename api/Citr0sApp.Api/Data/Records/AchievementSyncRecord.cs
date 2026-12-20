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
}
