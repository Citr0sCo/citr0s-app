using Citr0sApp.Api.Features.SteamApi.Types;
using Newtonsoft.Json;

namespace Citr0sApp.Api.Features.Activity;

public sealed class SteamActivityProvider : IActivityProvider
{
    public const string DefaultSteamId = "76561198044950293";
    private const int MaxTitles = 10;
    private const string SteamApiBaseUrl = "https://api.steampowered.com";
    private const string StoreAssetsBaseUrl = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string? _apiKey;
    private readonly string _steamId;

    public SteamActivityProvider(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
        _apiKey = Environment.GetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY");
        var steamId = Environment.GetEnvironmentVariable("ASPNETCORE_STEAM_ID");
        _steamId = string.IsNullOrWhiteSpace(steamId) ? DefaultSteamId : steamId;
    }

    public string Platform => ActivityPlatform.Steam;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

    /// <summary>Steam's profile and library stats keep coming from /api/steam, so only entries are returned here.</summary>
    public async Task<ActivityPollResult> Poll(CancellationToken cancellationToken)
    {
        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);

        var url = $"{SteamApiBaseUrl}/IPlayerService/GetOwnedGames/v0001/?key={_apiKey}&steamid={_steamId}&include_appinfo=1&include_played_free_games=1&format=json";
        using var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var parsed = JsonConvert.DeserializeObject<SteamApiUserOwnedGamesResponse>(body);

        // A private profile or bad key returns an empty "response" object: treat it as a failure so the last good feed is kept.
        var games = parsed?.Response?.Games
            ?? throw new InvalidOperationException("Steam did not return an owned games list.");

        var played = games
            .Where(game => game.Playtime2weeks > 0 && game.RtimeLastPlayed > 0)
            .OrderByDescending(game => game.RtimeLastPlayed)
            .Select(ToEntry)
            .ToList();

        return new ActivityPollResult
        {
            Entries = played.Take(MaxTitles).ToList(),
            Played = played
        };
    }

    private static ActivityEntry ToEntry(SteamApiUserOwnedGamesResponse.Game game)
    {
        return new ActivityEntry
        {
            Platform = ActivityPlatform.Steam,
            TitleId = game.Appid.ToString(),
            Title = game.Name,
            ImageUrls = GetImageUrls(game),
            StoreUrl = $"https://store.steampowered.com/app/{game.Appid}",
            LastPlayed = DateTimeOffset.FromUnixTimeSeconds(game.RtimeLastPlayed).UtcDateTime,
            RecentMinutes = game.Playtime2weeks,
            LifetimeMinutes = game.PlaytimeForever,
            RecentIsPartial = false
        };
    }

    /// <summary>
    /// Some apps have no community icon (img_icon_url is empty) or lack some store images,
    /// so give the client several candidates: icon, store header, then small capsule.
    /// </summary>
    public static List<string> GetImageUrls(SteamApiUserOwnedGamesResponse.Game game)
    {
        var urls = new List<string>();

        if (!string.IsNullOrWhiteSpace(game.ImgIconUrl))
            urls.Add($"https://media.steampowered.com/steamcommunity/public/images/apps/{game.Appid}/{game.ImgIconUrl}.jpg");

        urls.Add($"{StoreAssetsBaseUrl}/{game.Appid}/header.jpg");
        urls.Add($"{StoreAssetsBaseUrl}/{game.Appid}/capsule_184x69.jpg");

        return urls;
    }
}
