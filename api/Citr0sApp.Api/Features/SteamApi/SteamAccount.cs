namespace Citr0sApp.Api.Features.SteamApi;

/// <summary>The one Steam account the dashboard shows, from ASPNETCORE_STEAM_ID.</summary>
public static class SteamAccount
{
    public const string DefaultSteamId = "76561198044950293";

    public static string Id
    {
        get
        {
            var configured = Environment.GetEnvironmentVariable("ASPNETCORE_STEAM_ID");
            return string.IsNullOrWhiteSpace(configured) ? DefaultSteamId : configured;
        }
    }

    public static bool HasApiKey => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY"));
}
