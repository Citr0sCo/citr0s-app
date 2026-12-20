using System.Globalization;
using System.Net;
using Citr0sApp.Api.Features.SteamApi;
using Citr0sApp.Api.Features.SteamApi.Types;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Citr0sApp.Api.Features.Activity;

public sealed class SteamActivityProvider : IActivityProvider, IAchievementReader
{
    public const string DefaultSteamId = SteamAccount.DefaultSteamId;
    private const int MaxTitles = 10;
    private const string SteamApiBaseUrl = "https://api.steampowered.com";
    private const string StoreAssetsBaseUrl = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly string? _apiKey;
    private readonly string _steamId;

    public SteamActivityProvider(IHttpClientFactory httpClientFactory, TimeProvider? timeProvider = null)
    {
        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider ?? TimeProvider.System;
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

        var newest = games
            .Where(game => game.RtimeLastPlayed > 0)
            .OrderByDescending(game => game.RtimeLastPlayed)
            .ToList();
        var played = newest
            .Where(game => game.Playtime2weeks > 0)
            .Select(ToEntry)
            .ToList();

        var historyStart = new DateTimeOffset(AchievementSync.HistoryStart(_timeProvider.GetUtcNow().UtcDateTime)).ToUnixTimeSeconds();

        return new ActivityPollResult
        {
            // The newest games however long ago they were played; playtime history only needs the last two weeks'.
            Entries = newest.Take(MaxTitles).Select(ToEntry).ToList(),
            Played = played,
            Titles = games
                .Where(game => game.RtimeLastPlayed >= historyStart)
                .Select(ToEntry)
                .ToList(),
            // Steam's owned-games list has no achievement counts, so playtime is the marker: a title is read again after it was played.
            AchievementTitles = games
                .Where(game => game.RtimeLastPlayed > 0 && game.PlaytimeForever > 0)
                .Select(game => new AchievementTitle
                {
                    TitleId = game.Appid.ToString(CultureInfo.InvariantCulture),
                    TitleName = game.Name,
                    Marker = game.PlaytimeForever.ToString(CultureInfo.InvariantCulture),
                    LastActivityAt = DateTimeOffset.FromUnixTimeSeconds(game.RtimeLastPlayed).UtcDateTime
                })
                .ToList()
        };
    }

    /// <summary>Two requests per title (unlocks, then global rarity), well inside Steam's daily key limit.</summary>
    public int TitlesPerPoll => 10;

    public async Task<AchievementSet> GetAchievements(AchievementTitle title, CancellationToken cancellationToken)
    {
        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);

        var url = $"{SteamApiBaseUrl}/ISteamUserStats/GetPlayerAchievements/v1/?key={_apiKey}&steamid={_steamId}&appid={Uri.EscapeDataString(title.TitleId)}&l=english";
        using var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);

        // Games without achievements answer 400 "Requested app has no stats".
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return new AchievementSet();
        response.EnsureSuccessStatusCode();

        var stats = JObject.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false))["playerstats"];
        if (stats?["success"]?.Value<bool>() != true || stats["achievements"] is not JArray achievements)
            return new AchievementSet();

        var unlocks = achievements
            .Where(achievement => achievement["achieved"]?.Value<int>() == 1 && achievement["unlocktime"]?.Value<long>() > 0)
            .Select(achievement => new AchievementUnlock
            {
                AchievementId = achievement["apiname"]?.Value<string>() ?? string.Empty,
                Name = achievement["name"]?.Value<string>(),
                UnlockedAt = DateTimeOffset.FromUnixTimeSeconds(achievement["unlocktime"]!.Value<long>()).UtcDateTime
            })
            .Where(unlock => unlock.AchievementId.Length > 0)
            .ToList();

        var set = new AchievementSet
        {
            Unlocks = unlocks,
            Total = achievements.Count,
            Unlocked = achievements.Count(achievement => achievement["achieved"]?.Value<int>() == 1)
        };
        if (achievements.Count == 0)
            return set;

        var rates = await GetGlobalRates(client, title.TitleId, cancellationToken).ConfigureAwait(false);
        foreach (var unlock in unlocks)
            unlock.RarityPercent = rates.TryGetValue(unlock.AchievementId, out var percent) ? percent : null;
        set.AverageCompletion = AchievementSet.Mean(achievements.Select(achievement =>
            rates.TryGetValue(achievement["apiname"]?.Value<string>() ?? string.Empty, out var rate) ? rate : (double?)null));

        return set;
    }

    /// <summary>Global unlock percentages need no key: <c>{"achievementpercentages":{"achievements":[{"name":"ACH_X","percent":"12.3"}]}}</c>.</summary>
    private static async Task<Dictionary<string, double>> GetGlobalRates(HttpClient client, string appId, CancellationToken cancellationToken)
    {
        var byName = new Dictionary<string, double>(StringComparer.Ordinal);
        using var response = await client.GetAsync($"{SteamApiBaseUrl}/ISteamUserStats/GetGlobalAchievementPercentagesForApp/v2/?gameid={Uri.EscapeDataString(appId)}", cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            return byName;

        var percentages = JObject.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false))["achievementpercentages"]?["achievements"] as JArray;
        foreach (var item in percentages ?? new JArray())
        {
            var name = item["name"]?.Value<string>();
            if (name != null && double.TryParse(item["percent"]?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var percent))
                byName[name] = percent;
        }

        return byName;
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
            RecentIsPartial = false,
            ArtUrl = $"{StoreAssetsBaseUrl}/{game.Appid}/header.jpg"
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
