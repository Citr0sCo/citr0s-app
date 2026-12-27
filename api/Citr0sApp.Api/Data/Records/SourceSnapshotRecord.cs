namespace Citr0sApp.Api.Data.Records;

/// <summary>The last good reply from an outside source (Steam profile, Uptime Kuma, ...), as served to the dashboard.</summary>
public class SourceSnapshotRecord
{
    public string Key { get; set; } = string.Empty;
    public string Json { get; set; } = string.Empty;
    public DateTime RetrievedAt { get; set; }
}
