using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Xml;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Reads the owner's PS4/PS5 games from the PlayStation app's game list endpoint. It reports
/// lifetime play duration per title (PS3/Vita are not covered); two-week minutes are derived
/// from playtime snapshots. Each poll pages through the whole list (200 per request) for the
/// library stats and reads the trophy summary and presence; the online ID and avatar for the
/// profile are looked up once.
/// </summary>
public sealed class PsnActivityProvider : IActivityProvider, IAchievementReader
{
    private const string ApiBaseUrl = "https://m.np.playstation.com/api";
    private const int PageSize = 200;
    private const int MaxPages = 10;
    private const int MaxTitles = 10;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly PsnAuthClient _auth;
    private readonly ILogger<PsnActivityProvider> _logger;
    private readonly TimeProvider _timeProvider;
    private PlatformProfile? _profile;

    public PsnActivityProvider(IHttpClientFactory httpClientFactory, PsnAuthClient auth, ILogger<PsnActivityProvider> logger, TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _auth = auth;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public string Platform => ActivityPlatform.Psn;

    public bool IsConfigured => _auth.IsConfigured;

    public async Task<ActivityPollResult> Poll(CancellationToken cancellationToken)
    {
        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);

        var games = await GetAllGames(client, cancellationToken).ConfigureAwait(false);
        var since = _timeProvider.GetUtcNow().UtcDateTime - RecentPlaytimeCalculator.Window;
        var library = new PlatformLibrary
        {
            PlayedCount = games.Count,
            RecentlyActiveCount = games.Count(game => game.LastPlayed >= since),
            TotalPlaytimeMinutes = games.Sum(game => game.LifetimeMinutes ?? 0)
        };

        var accountId = await ReadTrophySummary(client, library, cancellationToken).ConfigureAwait(false);
        if (_profile == null && accountId != null)
            _profile = await ReadProfile(client, accountId, cancellationToken).ConfigureAwait(false);

        PlatformProfile? profile = null;
        if (_profile != null)
        {
            var presence = accountId != null ? await ReadPresence(client, accountId, cancellationToken).ConfigureAwait(false) : null;
            profile = new PlatformProfile
            {
                Name = _profile.Name,
                Url = _profile.Url,
                AvatarUrl = _profile.AvatarUrl,
                Status = presence?.Status,
                CurrentGame = presence?.CurrentGame,
                LastOnline = PresenceStatus.Latest(presence?.LastOnline, games.Max(game => game.LastPlayed))
            };
        }

        var historyStart = AchievementSync.HistoryStart(_timeProvider.GetUtcNow().UtcDateTime);
        var newest = games
            .Where(game => game.LastPlayed.HasValue)
            .OrderByDescending(game => game.LastPlayed)
            .ToList();
        var played = newest.Where(game => game.LastPlayed >= since).ToList();

        return new ActivityPollResult
        {
            // The newest games however long ago they were played; playtime history only needs the last two weeks'.
            Entries = newest.Take(MaxTitles).ToList(),
            Played = played,
            KnownTotals = games,
            Titles = games.Where(game => game.LastPlayed >= historyStart).ToList(),
            AchievementTitles = await ReadTrophyTitles(client, cancellationToken).ConfigureAwait(false),
            Library = library,
            Profile = profile
        };
    }

    /// <summary>Lists trophy sets with at least one trophy earned. A failure is logged and skips trophy syncing this poll.</summary>
    private async Task<List<AchievementTitle>> ReadTrophyTitles(HttpClient client, CancellationToken cancellationToken)
    {
        var titles = new List<AchievementTitle>();
        try
        {
            for (int page = 0, offset = 0; page < MaxPages; page++)
            {
                using var document = JsonDocument.Parse(await GetJson(client, $"{ApiBaseUrl}/trophy/v1/users/me/trophyTitles?limit=800&offset={offset}", cancellationToken).ConfigureAwait(false));
                var root = document.RootElement;
                if (!root.TryGetProperty("trophyTitles", out var items) || items.ValueKind != JsonValueKind.Array)
                    throw new JsonException("PSN did not return a trophy titles list.");

                titles.AddRange(items.EnumerateArray().Select(ToAchievementTitle).OfType<AchievementTitle>());

                var total = root.TryGetProperty("totalItemCount", out var count) && count.ValueKind == JsonValueKind.Number ? count.GetInt32() : 0;
                offset += items.GetArrayLength();
                if (items.GetArrayLength() == 0 || offset >= total)
                    break;
            }
        }
        catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException or PsnAuthException) && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Reading the PSN trophy titles failed; trophy syncing is skipped until the next poll.");
            return new List<AchievementTitle>();
        }

        return titles;
    }

    private static AchievementTitle? ToAchievementTitle(JsonElement item)
    {
        var id = GetString(item, "npCommunicationId");
        var name = GetString(item, "trophyTitleName");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name)
            || !DateTime.TryParse(GetString(item, "lastUpdatedDateTime"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var updated)
            || !item.TryGetProperty("earnedTrophies", out var earned) || earned.ValueKind != JsonValueKind.Object)
            return null;

        var counts = new[] { "platinum", "gold", "silver", "bronze" }.Select(type => GetInt(earned, type)).ToArray();
        if (counts.Sum() == 0)
            return null;

        return new AchievementTitle
        {
            TitleId = id,
            TitleName = name,
            Marker = $"{updated:O}/{string.Join(",", counts)}",
            LastActivityAt = updated,
            ServiceName = GetString(item, "npServiceName") ?? "trophy"
        };
    }

    /// <summary>Two requests per title: the owner's earned dates, then the trophy names.</summary>
    public int TitlesPerPoll => 10;

    public async Task<AchievementSet> GetAchievements(AchievementTitle title, CancellationToken cancellationToken)
    {
        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);

        var query = $"npCommunicationIds/{Uri.EscapeDataString(title.TitleId)}/trophyGroups/all/trophies?npServiceName={Uri.EscapeDataString(title.ServiceName ?? "trophy")}";
        using var earnedDocument = JsonDocument.Parse(await GetJson(client, $"{ApiBaseUrl}/trophy/v1/users/me/{query}", cancellationToken).ConfigureAwait(false));
        if (!earnedDocument.RootElement.TryGetProperty("trophies", out var earnedTrophies) || earnedTrophies.ValueKind != JsonValueKind.Array)
            throw new JsonException("PSN did not return the earned trophies.");

        // The owner's list holds every trophy of the set, earned or not, each with its global earn rate.
        var set = new AchievementSet
        {
            Total = earnedTrophies.GetArrayLength(),
            Unlocked = earnedTrophies.EnumerateArray().Count(trophy => trophy.TryGetProperty("earned", out var earned) && earned.ValueKind == JsonValueKind.True),
            AverageCompletion = AchievementSet.Mean(earnedTrophies.EnumerateArray().Select(trophy =>
                double.TryParse(GetString(trophy, "trophyEarnedRate"), NumberStyles.Float, CultureInfo.InvariantCulture, out var rate) ? rate : (double?)null))
        };
        var unlocks = set.Unlocks;
        foreach (var trophy in earnedTrophies.EnumerateArray())
        {
            if (!trophy.TryGetProperty("earned", out var earned) || earned.ValueKind != JsonValueKind.True
                || !DateTime.TryParse(GetString(trophy, "earnedDateTime"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var earnedAt))
                continue;

            unlocks.Add(new AchievementUnlock
            {
                AchievementId = trophy.TryGetProperty("trophyId", out var id) ? id.GetRawText() : string.Empty,
                UnlockedAt = earnedAt,
                TrophyType = GetString(trophy, "trophyType"),
                RarityPercent = double.TryParse(GetString(trophy, "trophyEarnedRate"), NumberStyles.Float, CultureInfo.InvariantCulture, out var rate) ? rate : null
            });
        }

        if (unlocks.Count == 0)
            return set;

        using var namesDocument = JsonDocument.Parse(await GetJson(client, $"{ApiBaseUrl}/trophy/v1/{query}", cancellationToken).ConfigureAwait(false));
        if (namesDocument.RootElement.TryGetProperty("trophies", out var definitions) && definitions.ValueKind == JsonValueKind.Array)
        {
            var byId = definitions.EnumerateArray()
                .Where(definition => definition.TryGetProperty("trophyId", out _))
                .ToDictionary(definition => definition.GetProperty("trophyId").GetRawText(), definition => definition);
            foreach (var unlock in unlocks)
            {
                if (!byId.TryGetValue(unlock.AchievementId, out var definition))
                    continue;
                unlock.Name = GetString(definition, "trophyName");
                unlock.IconUrl = GetString(definition, "trophyIconUrl");
            }
        }

        return set;
    }

    private async Task<List<ActivityEntry>> GetAllGames(HttpClient client, CancellationToken cancellationToken)
    {
        var games = new List<ActivityEntry>();
        for (int page = 0, offset = 0; page < MaxPages; page++)
        {
            var body = await GetJson(client, $"{ApiBaseUrl}/gamelist/v2/users/me/titles?categories=ps4_game,ps5_native_game&limit={PageSize}&offset={offset}", cancellationToken).ConfigureAwait(false);
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            if (!root.TryGetProperty("titles", out var titles) || titles.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException("PSN did not return a titles list.");

            games.AddRange(titles.EnumerateArray().Select(ToEntry).OfType<ActivityEntry>());

            var nextOffset = root.TryGetProperty("nextOffset", out var next) && next.ValueKind == JsonValueKind.Number ? next.GetInt32() : (int?)null;
            var total = root.TryGetProperty("totalItemCount", out var count) && count.ValueKind == JsonValueKind.Number ? count.GetInt32() : 0;
            if (titles.GetArrayLength() == 0 || nextOffset == null || nextOffset <= offset || nextOffset >= total)
                break;

            offset = nextOffset.Value;
        }

        return games;
    }

    /// <summary>Fills the trophy level and counts and returns the account ID. A failure is logged and leaves them unknown.</summary>
    private async Task<string?> ReadTrophySummary(HttpClient client, PlatformLibrary library, CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(await GetJson(client, $"{ApiBaseUrl}/trophy/v1/users/me/trophySummary", cancellationToken).ConfigureAwait(false));
            var root = document.RootElement;

            library.TrophyLevel = root.TryGetProperty("trophyLevel", out var level) && level.ValueKind == JsonValueKind.Number ? level.GetInt32() : null;
            if (root.TryGetProperty("earnedTrophies", out var earned) && earned.ValueKind == JsonValueKind.Object)
            {
                library.Trophies = new TrophyCounts
                {
                    Platinum = GetInt(earned, "platinum"),
                    Gold = GetInt(earned, "gold"),
                    Silver = GetInt(earned, "silver"),
                    Bronze = GetInt(earned, "bronze")
                };
            }

            return GetString(root, "accountId");
        }
        catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException or PsnAuthException) && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Reading the PSN trophy summary failed; trophy stats keep their last known values.");
            return null;
        }
    }

    private async Task<PlatformProfile?> ReadProfile(HttpClient client, string accountId, CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(await GetJson(client, $"{ApiBaseUrl}/userProfile/v1/internal/users/{Uri.EscapeDataString(accountId)}/profiles", cancellationToken).ConfigureAwait(false));
            var onlineId = GetString(document.RootElement, "onlineId");
            if (string.IsNullOrWhiteSpace(onlineId))
                return null;

            return new PlatformProfile
            {
                Name = onlineId,
                Url = $"https://profile.playstation.com/{Uri.EscapeDataString(onlineId)}",
                AvatarUrl = GetAvatarUrl(document.RootElement)
            };
        }
        catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException or PsnAuthException) && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Reading the PSN profile failed; the profile link is retried on the next poll.");
            return null;
        }
    }

    /// <summary>The largest avatar, over HTTPS (PSN lists them as http:// links, which the HTTPS dashboard would block).</summary>
    private static string? GetAvatarUrl(JsonElement profile)
    {
        if (!profile.TryGetProperty("avatars", out var avatars) || avatars.ValueKind != JsonValueKind.Array)
            return null;

        string[] preference = { "xl", "l", "m", "s" };
        var url = avatars.EnumerateArray()
            .Select(avatar => (Size: GetString(avatar, "size"), Url: GetString(avatar, "url")))
            .Where(avatar => !string.IsNullOrWhiteSpace(avatar.Url))
            .OrderBy(avatar => Array.IndexOf(preference, avatar.Size) is var index && index >= 0 ? index : preference.Length)
            .Select(avatar => avatar.Url)
            .FirstOrDefault();

        return url != null && url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "https://" + url["http://".Length..] : url;
    }

    /// <summary>
    /// Reads the owner's presence: <c>{"basicPresence": {"primaryPlatformInfo": {"onlineStatus": "offline", "lastOnlineDate": "..."}}}</c>,
    /// with the active title under <c>gameTitleInfoList</c> when online.
    /// A failure is logged and leaves the status unknown for this poll.
    /// </summary>
    private async Task<(string? Status, string? CurrentGame, DateTime? LastOnline)?> ReadPresence(HttpClient client, string accountId, CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(await GetJson(client, $"{ApiBaseUrl}/userProfile/v1/internal/users/{Uri.EscapeDataString(accountId)}/basicPresences?type=primary", cancellationToken).ConfigureAwait(false));
            if (!document.RootElement.TryGetProperty("basicPresence", out var presence) || presence.ValueKind != JsonValueKind.Object)
                return null;

            var platform = presence.TryGetProperty("primaryPlatformInfo", out var info) && info.ValueKind == JsonValueKind.Object ? info : presence;
            var status = GetString(platform, "onlineStatus")?.ToLowerInvariant() switch
            {
                "online" => PresenceStatus.Online,
                "standby" => PresenceStatus.Away,
                "offline" => PresenceStatus.Offline,
                _ => null
            };

            var lastOnlineText = GetString(platform, "lastOnlineDate") ?? GetString(presence, "lastAvailableDate");
            DateTime? lastOnline = DateTime.TryParse(lastOnlineText, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
                ? parsed
                : null;

            var currentGame = status == PresenceStatus.Online ? GetCurrentGame(presence) : null;
            return (status, currentGame, lastOnline);
        }
        catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException or PsnAuthException) && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Reading the PSN presence failed; the status is retried on the next poll.");
            return null;
        }
    }

    private static string? GetCurrentGame(JsonElement presence)
    {
        if (!presence.TryGetProperty("gameTitleInfoList", out var games) || games.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var game in games.EnumerateArray())
        {
            var title = GetString(game, "titleName");
            if (!string.IsNullOrWhiteSpace(title))
                return title;
        }

        return null;
    }

    /// <summary>GETs a PSN API URL. A cached access token can be revoked early: on 401, sign in again once and retry.</summary>
    private async Task<string> GetJson(HttpClient client, string url, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await _auth.GetAccessToken(cancellationToken).ConfigureAwait(false));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 1)
            {
                _auth.InvalidateAccessToken();
                continue;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static ActivityEntry? ToEntry(JsonElement title)
    {
        var titleId = GetString(title, "titleId");
        var name = GetString(title, "localizedName") ?? GetString(title, "name");
        if (string.IsNullOrWhiteSpace(titleId) || string.IsNullOrWhiteSpace(name))
            return null;

        if (!DateTime.TryParse(GetString(title, "lastPlayedDateTime"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var lastPlayed))
            return null;

        return new ActivityEntry
        {
            Platform = ActivityPlatform.Psn,
            TitleId = titleId,
            Title = name,
            ImageUrls = new[] { GetString(title, "localizedImageUrl"), GetString(title, "imageUrl") }
                .OfType<string>()
                .Where(url => url.Length > 0)
                .Distinct()
                .ToList(),
            StoreUrl = GetConceptUrl(title),
            LastPlayed = lastPlayed,
            LifetimeMinutes = ParseDurationMinutes(GetString(title, "playDuration")),
            RecentMinutes = null,
            Genres = GetGenres(title),
            ArtUrl = GetArtUrl(title)
        };
    }

    /// <summary>Wide artwork from the title's concept media, in order of how well it suits a background.</summary>
    private static string? GetArtUrl(JsonElement title)
    {
        if (!title.TryGetProperty("concept", out var concept) || concept.ValueKind != JsonValueKind.Object
            || !concept.TryGetProperty("media", out var media) || media.ValueKind != JsonValueKind.Object
            || !media.TryGetProperty("images", out var images) || images.ValueKind != JsonValueKind.Array)
            return null;

        string[] preference = { "GAMEHUB_COVER_ART", "BACKGROUND_LAYER_ART", "FOUR_BY_THREE_BANNER" };
        return images.EnumerateArray()
            .Select(image => (Type: GetString(image, "type"), Url: GetString(image, "url")))
            .Where(image => image.Type != null && Array.IndexOf(preference, image.Type) >= 0 && !string.IsNullOrWhiteSpace(image.Url))
            .OrderBy(image => Array.IndexOf(preference, image.Type))
            .Select(image => image.Url)
            .FirstOrDefault();
    }

    private static List<string>? GetGenres(JsonElement title)
    {
        if (!title.TryGetProperty("concept", out var concept) || concept.ValueKind != JsonValueKind.Object
            || !concept.TryGetProperty("genres", out var genres) || genres.ValueKind != JsonValueKind.Array)
            return null;

        var names = genres.EnumerateArray()
            .Where(genre => genre.ValueKind == JsonValueKind.String)
            .Select(genre => genre.GetString()!)
            .Where(genre => genre.Length > 0)
            .ToList();
        return names.Count > 0 ? names : null;
    }

    private static string? GetConceptUrl(JsonElement title)
    {
        if (!title.TryGetProperty("concept", out var concept) || concept.ValueKind != JsonValueKind.Object)
            return null;

        var id = GetString(concept, "id");
        return string.IsNullOrWhiteSpace(id) ? null : $"https://store.playstation.com/concept/{id}";
    }

    /// <summary>Parses an ISO 8601 duration such as "PT142H30M33S" into whole minutes.</summary>
    public static int? ParseDurationMinutes(string? duration)
    {
        if (string.IsNullOrWhiteSpace(duration))
            return null;

        try
        {
            return (int)XmlConvert.ToTimeSpan(duration).TotalMinutes;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    private static int GetInt(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : 0;
    }

    private static string? GetString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }
}
