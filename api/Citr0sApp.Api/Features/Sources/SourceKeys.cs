namespace Citr0sApp.Api.Features.Sources;

public static class SourceKeys
{
    public static string SteamProfile(string steamId) => $"steam:{steamId}:profile";
    public static string SteamDecoration(string steamId) => $"steam:{steamId}:decoration";
    public static string SteamStats(string steamId) => $"steam:{steamId}:stats";
    public const string UptimeKumaStatus = "uptime-kuma:status";
}
