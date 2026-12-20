using Citr0sApp.Api.Core.Types;
using Citr0sApp.Api.Features.Activity.Types;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Holds the last successful result per platform. A failed poll marks the platform stale
/// but keeps its previous entries, so the dashboard keeps showing them. A poll that could not
/// read the profile or library keeps the previous ones too.
/// </summary>
public sealed class ActivityFeedCache
{
    private readonly object _lock = new();
    private readonly Dictionary<string, PlatformState> _platforms = new();

    public void Update(string platform, ActivityPollResult result, DateTime updatedAt)
    {
        lock (_lock)
        {
            _platforms.TryGetValue(platform, out var previous);
            _platforms[platform] = new PlatformState(
                result.Entries.ToList(),
                updatedAt,
                IsStale: false,
                result.Profile ?? previous?.Profile,
                result.Library ?? previous?.Library);
        }
    }

    public void MarkFailure(string platform)
    {
        lock (_lock)
        {
            _platforms[platform] = _platforms.TryGetValue(platform, out var state)
                ? state with { IsStale = true }
                : new PlatformState(new List<ActivityEntry>(), null, IsStale: true, null, null);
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
                    .Select(pair => ToStatus(pair.Key, pair.Value))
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

    /// <summary>One platform's entries, most recently played first, and its status; null when it has never been polled.</summary>
    public (List<ActivityEntry> Entries, ActivityPlatformStatus Status)? GetPlatform(string platform)
    {
        lock (_lock)
        {
            if (!_platforms.TryGetValue(platform, out var state))
                return null;

            var entries = state.Entries
                .OrderByDescending(entry => entry.LastPlayed.HasValue)
                .ThenByDescending(entry => entry.LastPlayed)
                .ToList();
            return (entries, ToStatus(platform, state));
        }
    }

    private static ActivityPlatformStatus ToStatus(string platform, PlatformState state) => new()
    {
        Platform = platform,
        LastUpdatedAt = state.LastUpdatedAt,
        IsStale = state.IsStale,
        Profile = state.Profile,
        Library = state.Library
    };

    private sealed record PlatformState(List<ActivityEntry> Entries, DateTime? LastUpdatedAt, bool IsStale, PlatformProfile? Profile, PlatformLibrary? Library);
}
