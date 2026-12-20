using Citr0sApp.Api.Core.Types;

namespace Citr0sApp.Api.Features.Activity.Types;

public class ActivityFeedResponse : CommunicationResponse
{
    /// <summary>Entries from every platform, most recently played first.</summary>
    public List<ActivityEntry> Entries { get; set; } = new();

    public List<ActivityPlatformStatus> Platforms { get; set; } = new();
}

public class ActivityPlatformStatus
{
    public string Platform { get; set; } = string.Empty;

    /// <summary>When this platform's entries were last read successfully.</summary>
    public DateTime? LastUpdatedAt { get; set; }

    /// <summary>True when the latest poll failed and the entries are from an earlier poll.</summary>
    public bool IsStale { get; set; }

    public PlatformProfile? Profile { get; set; }

    public PlatformLibrary? Library { get; set; }
}
