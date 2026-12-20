using Citr0sApp.Api.Core.Types;
using Citr0sApp.Api.Features.Activity.Types;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Holds the last successful result per platform. A failed poll marks the platform stale
/// but keeps its previous entries, so the dashboard keeps showing them.
/// </summary>
public sealed class ActivityFeedCache
{
    private readonly object _lock = new();
    private readonly Dictionary<string, PlatformState> _platforms = new();

    public void Update(string platform, IReadOnlyList<ActivityEntry> entries, DateTime updatedAt)
    {
        lock (_lock)
        {
            _platforms[platform] = new PlatformState(entries.ToList(), updatedAt, IsStale: false);
        }
    }

    public void MarkFailure(string platform)
    {
        lock (_lock)
        {
            _platforms[platform] = _platforms.TryGetValue(platform, out var state)
                ? state with { IsStale = true }
                : new PlatformState(new List<ActivityEntry>(), null, IsStale: true);
        }
    }

    public ActivityFeedResponse GetFeed()
    {
        lock (_lock)
        {
            var response = new ActivityFeedResponse
            {
                Entries = _platforms.Values
                    .SelectMany(state => state.Entries)
                    .OrderByDescending(entry => entry.LastPlayed.HasValue)
                    .ThenByDescending(entry => entry.LastPlayed)
                    .ToList(),
                Platforms = _platforms
                    .OrderBy(pair => pair.Key)
                    .Select(pair => new ActivityPlatformStatus
                    {
                        Platform = pair.Key,
                        LastUpdatedAt = pair.Value.LastUpdatedAt,
                        IsStale = pair.Value.IsStale
                    })
                    .ToList()
            };

            if (_platforms.Count > 0 && _platforms.Values.All(state => state.LastUpdatedAt == null))
            {
                response.AddError(new Error
                {
                    Code = ErrorCode.ThirdPartyApiError,
                    UserMessage = "Recent activity is currently unavailable.",
                    TechnicalMessage = "No activity provider has completed a successful poll."
                });
            }

            return response;
        }
    }

    private sealed record PlatformState(List<ActivityEntry> Entries, DateTime? LastUpdatedAt, bool IsStale);
}
