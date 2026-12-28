using Citr0sApp.Api.Data.Records;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Tells a game started while the dashboard was watching, whose first total was all played now,
/// from an old one that only turned up again, whose first total may be years of playing.
/// </summary>
public static class NewGame
{
    /// <summary>The longest session a platform may report at once (PSN reports when a session ends).</summary>
    public static readonly TimeSpan LongestSession = TimeSpan.FromDays(1);

    /// <param name="titleFirstSeen">When a poll first listed the title.</param>
    /// <param name="platformFirstPolled">When the platform was first polled: the titles listed then are not new.</param>
    /// <param name="previouslyPolled">The last poll before this total was seen.</param>
    /// <param name="total">The title's first known lifetime minutes.</param>
    /// <param name="lastPlayed">When the platform says it was last played: long ago means it is not new.</param>
    /// <param name="capturedAt">When that total was seen.</param>
    public static bool IsNew(DateTime titleFirstSeen, DateTime platformFirstPolled, DateTime previouslyPolled, int total, DateTime? lastPlayed, DateTime capturedAt)
    {
        var unwatched = capturedAt > previouslyPolled ? capturedAt - previouslyPolled : TimeSpan.Zero;
        return total > 0
            && titleFirstSeen > platformFirstPolled
            && titleFirstSeen <= capturedAt
            && capturedAt - titleFirstSeen < LongestSession
            && lastPlayed >= previouslyPolled - LongestSession
            && TimeSpan.FromMinutes(total) <= LongestSession + unwatched;
    }

    /// <summary>The zero total a new game had before its first minutes, dated to when they began.</summary>
    public static PlaytimeSnapshotRecord Unplayed(string platform, string titleId, string title, string? imageUrl, int total, DateTime? lastPlayed, DateTime capturedAt) => new()
    {
        Platform = platform,
        TitleId = titleId,
        Title = title,
        ImageUrl = imageUrl,
        LifetimeMinutes = 0,
        LastPlayedAt = null,
        CapturedAt = (lastPlayed < capturedAt ? lastPlayed.Value : capturedAt).AddMinutes(-total)
    };
}
