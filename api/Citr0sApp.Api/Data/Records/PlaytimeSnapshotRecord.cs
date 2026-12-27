namespace Citr0sApp.Api.Data.Records;

/// <summary>
/// One observation of a title's playtime on a platform. A row is only written when the
/// title's lifetime minutes or last-played time changed, so the value in force at any
/// moment is the latest row captured at or before it.
/// </summary>
public class PlaytimeSnapshotRecord
{
    public long Id { get; set; }
    public string Platform { get; set; } = string.Empty;
    public string TitleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public int? LifetimeMinutes { get; set; }
    public DateTime? LastPlayedAt { get; set; }
    public DateTime CapturedAt { get; set; }
}
