namespace Citr0sApp.Api.Data.Records;

/// <summary>
/// A platform's last successfully read profile, kept so the dashboard's badge survives restarts
/// and polls where the profile lookup failed (Xbox Live throttles OpenXBL's account lookup).
/// </summary>
public class PlatformProfileRecord
{
    public string Platform { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }

    /// <summary>Xbox only: the gamerscore read with the profile.</summary>
    public int? Gamerscore { get; set; }

    public DateTime UpdatedAt { get; set; }
}
