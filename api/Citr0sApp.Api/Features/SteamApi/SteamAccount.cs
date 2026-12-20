namespace Citr0sApp.Api.Features.SteamApi;

/// <summary>
/// The one Steam account the dashboard shows: ASPNETCORE_STEAM_ID (a SteamID64), read with
/// ASPNETCORE_STEAM_API_KEY. Steam is skipped unless both are set.
/// </summary>
public static class SteamAccount
{
    public static string? Id
    {
        get
        {
            var configured = Environment.GetEnvironmentVariable("ASPNETCORE_STEAM_ID");
            return string.IsNullOrWhiteSpace(configured) ? null : configured.Trim();
        }
    }

    public static string? ApiKey
    {
        get
        {
            var configured = Environment.GetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY");
            return string.IsNullOrWhiteSpace(configured) ? null : configured;
        }
    }

    public static bool IsConfigured => Id != null && ApiKey != null;
}
