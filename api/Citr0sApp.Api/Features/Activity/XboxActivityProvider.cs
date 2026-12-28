using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Reads the key owner's Xbox title history through OpenXBL (https://xbl.io). Lifetime minutes
/// come from the "MinutesPlayed" stat, which some titles do not publish: those entries keep
/// LifetimeMinutes null and the dashboard shows their last-played date instead.
/// OpenXBL wraps Xbox Live's response as <c>{"content": {...}, "code": 200}</c>.
/// Each poll makes 4 requests: title history, minutes played, the account (gamertag, gamerpic,
/// gamerscore) and presence (online status, last seen).
/// </summary>
public sealed class XboxActivityProvider : IActivityProvider, IAchievementReader
{
    private const string BaseUrl = "https://xbl.io/api/v2";
    private const string MinutesPlayedStat = "MinutesPlayed";
    private const int MaxTitles = 10;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<XboxActivityProvider> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly string? _apiKey;
    private string? _xuid;
    private bool _readKnownTotals;

    public XboxActivityProvider(IHttpClientFactory httpClientFactory, ILogger<XboxActivityProvider> logger, TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _timeProvider = timeProvider;
        _apiKey = Environment.GetEnvironmentVariable("ASPNETCORE_OPENXBL_API_KEY");
    }

    public string Platform => ActivityPlatform.Xbox;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<ActivityPollResult> Poll(CancellationToken cancellationToken)
    {
        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);
        client.DefaultRequestHeaders.Add("X-Authorization", _apiKey);
        client.DefaultRequestHeaders.Add("Accept", "application/json");

        using var historyResponse = await client.GetAsync($"{BaseUrl}/player/titleHistory", cancellationToken).ConfigureAwait(false);
        historyResponse.EnsureSuccessStatusCode();
        await using var historyStream = await historyResponse.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var history = await JsonDocument.ParseAsync(historyStream, cancellationToken: cancellationToken).ConfigureAwait(false);
        var historyContent = Unwrap(history.RootElement);

        var xuid = GetString(historyContent, "xuid");
        _xuid = string.IsNullOrWhiteSpace(xuid) ? _xuid : xuid;
        if (!TryGetProperty(historyContent, "titles", out var titles) || titles.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("OpenXBL did not return a titles list.");

        var since = _timeProvider.GetUtcNow().UtcDateTime - RecentPlaytimeCalculator.Window;
        var games = titles.EnumerateArray()
            .Select(ToEntry)
            .OfType<ActivityEntry>()
            .ToList();
        var newest = games
            .Where(entry => entry.LastPlayed.HasValue)
            .OrderByDescending(entry => entry.LastPlayed)
            .ToList();
        var played = newest.Where(entry => entry.LastPlayed >= since).ToList();
        // The newest games however long ago they were played; playtime history only needs the last two weeks'.
        var entries = newest.Take(MaxTitles).ToList();

        // One stats request covers the feed and every recently played title, so history is not limited to the feed.
        var withMinutes = entries.Union(played).ToList();
        if (withMinutes.Count > 0 && !string.IsNullOrWhiteSpace(xuid))
            await FillLifetimeMinutes(client, xuid, withMinutes, cancellationToken).ConfigureAwait(false);

        var account = await GetAccount(client, cancellationToken).ConfigureAwait(false);
        var profile = account?.Profile;
        if (profile != null)
        {
            var presence = await GetPresence(client, cancellationToken).ConfigureAwait(false);
            profile.Status = presence?.Status;
            profile.CurrentGame = presence?.CurrentGame;
            profile.LastOnline = PresenceStatus.Latest(presence?.LastSeen, games.Max(game => game.LastPlayed));
        }

        // Xbox gives minutes only when asked per title, so the rest of the library is read once per
        // start (until it works), as the starting totals of games that may be played again.
        var knownTotals = withMinutes;
        var others = games.Except(withMinutes).ToList();
        if (!_readKnownTotals && others.Count > 0 && !string.IsNullOrWhiteSpace(xuid))
        {
            _readKnownTotals = await FillLifetimeMinutes(client, xuid, others, cancellationToken).ConfigureAwait(false);
            knownTotals = games;
        }

        var historyStart = AchievementSync.HistoryStart(_timeProvider.GetUtcNow().UtcDateTime);

        return new ActivityPollResult
        {
            Entries = entries,
            Played = played,
            KnownTotals = knownTotals.Where(entry => entry.LifetimeMinutes.HasValue).ToList(),
            Titles = games.Where(game => game.LastPlayed >= historyStart).ToList(),
            AchievementTitles = titles.EnumerateArray().Select(ToAchievementTitle).OfType<AchievementTitle>().ToList(),
            Profile = profile,
            Library = new PlatformLibrary
            {
                PlayedCount = games.Count,
                RecentlyActiveCount = games.Count(game => game.LastPlayed >= since),
                AchievementsUnlocked = TryGetProperty(historyContent, "achievementSummary", out var summary) ? GetInt(summary, "totalAchievementsUnlocked") : null,
                Gamerscore = account?.Gamerscore
            }
        };
    }

    /// <summary>Reads the gamertag and gamerscore. A failure is logged and leaves both unknown for this poll.</summary>
    private async Task<(PlatformProfile? Profile, int? Gamerscore)?> GetAccount(HttpClient client, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync($"{BaseUrl}/account", cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

            var content = Unwrap(document.RootElement);

            // Xbox Live throttles per endpoint, and OpenXBL passes its reply through with a 200.
            if (TryGetProperty(content, "limitType", out _) && TryGetProperty(content, "maxRequests", out var maxRequests))
            {
                _logger.LogWarning(
                    "Xbox Live rate-limited the account lookup ({Current} of {Max} requests per {Period} s); the Xbox profile link and gamerscore keep their last known values.",
                    GetString(content, "currentRequests"), maxRequests.ToString(), GetString(content, "periodInSeconds"));
                return null;
            }

            if (!TryGetProperty(content, "profileUsers", out var users) || users.ValueKind != JsonValueKind.Array || users.GetArrayLength() == 0
                || !TryGetProperty(users[0], "settings", out var settings) || settings.ValueKind != JsonValueKind.Array)
            {
                // Keys only: the settings hold the owner's real name and bio.
                var keys = content.ValueKind == JsonValueKind.Object ? string.Join(", ", content.EnumerateObject().Select(property => property.Name)) : content.ValueKind.ToString();
                _logger.LogWarning("OpenXBL account response had no profile settings (got: {Keys}); the Xbox profile link and gamerscore keep their last known values.", keys);
                return null;
            }

            string? Setting(string id) => settings.EnumerateArray()
                .Where(setting => id.Equals(GetString(setting, "id"), StringComparison.OrdinalIgnoreCase))
                .Select(setting => GetString(setting, "value"))
                .FirstOrDefault();

            var gamertag = Setting("Gamertag");
            var gamerpic = Setting("GameDisplayPicRaw");
            var profile = string.IsNullOrWhiteSpace(gamertag)
                ? null
                : new PlatformProfile
                {
                    Name = gamertag,
                    Url = $"https://www.xbox.com/en-US/play/user/{Uri.EscapeDataString(gamertag)}",
                    AvatarUrl = string.IsNullOrWhiteSpace(gamerpic) ? null : gamerpic
                };
            int? gamerscore = int.TryParse(Setting("Gamerscore"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var score) ? score : null;

            return (profile, gamerscore);
        }
        catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException) && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Reading the Xbox account failed; the profile link and gamerscore keep their last known values.");
            return null;
        }
    }

    /// <summary>
    /// Reads the owner's presence: <c>[{"state": "Online", "lastSeen": {"timestamp": "..."}}]</c>,
    /// with the active titles under <c>devices[].titles[]</c> when online.
    /// A failure is logged and leaves the status unknown for this poll.
    /// </summary>
    private async Task<(string? Status, string? CurrentGame, DateTime? LastSeen)?> GetPresence(HttpClient client, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync($"{BaseUrl}/presence", cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

            // Presence wraps an array: {"content":[{...}],"code":200}, which Unwrap leaves alone.
            var content = TryGetProperty(document.RootElement, "content", out var wrapped) ? wrapped : document.RootElement;
            if (TryGetProperty(content, "limitType", out _))
            {
                _logger.LogWarning("Xbox Live rate-limited the presence lookup; the Xbox status keeps its last known value.");
                return null;
            }

            var presence = content.ValueKind == JsonValueKind.Array && content.GetArrayLength() > 0 ? content[0] : content;
            if (presence.ValueKind != JsonValueKind.Object)
                return null;

            var status = GetString(presence, "state")?.ToLowerInvariant() switch
            {
                "online" => PresenceStatus.Online,
                "away" => PresenceStatus.Away,
                "offline" => PresenceStatus.Offline,
                _ => null
            };

            DateTime? lastSeen = TryGetProperty(presence, "lastSeen", out var seen)
                && DateTime.TryParse(GetString(seen, "timestamp"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var timestamp)
                    ? timestamp
                    : null;

            var currentGame = status == PresenceStatus.Online ? GetCurrentGame(presence) : null;
            return (status, currentGame, lastSeen);
        }
        catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException) && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Reading the Xbox presence failed; the status keeps its last known value.");
            return null;
        }
    }

    /// <summary>The first active game title in the presence, skipping the console's Home shell and apps.</summary>
    private static string? GetCurrentGame(JsonElement presence)
    {
        if (!TryGetProperty(presence, "devices", out var devices) || devices.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var device in devices.EnumerateArray())
        {
            if (!TryGetProperty(device, "titles", out var titles) || titles.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var title in titles.EnumerateArray())
            {
                var type = GetString(title, "type");
                if (!string.IsNullOrWhiteSpace(type) && !"Game".Equals(type, StringComparison.OrdinalIgnoreCase))
                    continue;

                var name = GetString(title, "name");
                if (string.IsNullOrWhiteSpace(name) || "Home".Equals(name, StringComparison.OrdinalIgnoreCase))
                    continue;

                return name;
            }
        }

        return null;
    }

    /// <summary>Xbox One and Series titles with at least one unlock; the marker is the unlock count and gamerscore.</summary>
    private static AchievementTitle? ToAchievementTitle(JsonElement title)
    {
        var entry = ToEntry(title);
        if (entry?.LastPlayed is not { } lastPlayed || IsXbox360Only(title)
            || !TryGetProperty(title, "achievement", out var achievement)
            || GetInt(achievement, "currentAchievements") is not > 0)
            return null;

        return new AchievementTitle
        {
            TitleId = entry.TitleId,
            TitleName = entry.Title,
            Marker = $"{GetInt(achievement, "currentAchievements")}/{GetInt(achievement, "currentGamerscore")}",
            LastActivityAt = lastPlayed
        };
    }

    /// <summary>Xbox 360 games keep their achievements in a separate legacy service, which is not read.</summary>
    private static bool IsXbox360Only(JsonElement title)
    {
        return TryGetProperty(title, "devices", out var devices) && devices.ValueKind == JsonValueKind.Array
            && devices.EnumerateArray().All(device => "Xbox360".Equals(device.GetString(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>One request per title (more only for very long lists), keeping polls far below OpenXBL's 150 an hour.</summary>
    public int TitlesPerPoll => 6;

    public async Task<AchievementSet> GetAchievements(AchievementTitle title, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_xuid))
            throw new InvalidOperationException("The Xbox user ID is not known yet; it comes from the title history.");

        // Long achievement lists (Ryse, S.T.A.L.K.E.R. 2) took over 20 seconds through OpenXBL.
        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(60);
        client.DefaultRequestHeaders.Add("X-Authorization", _apiKey);
        client.DefaultRequestHeaders.Add("Accept", "application/json");

        // The player list holds every achievement of the title, achieved or not, each with its rarity.
        var set = new AchievementSet { Total = 0 };
        var rates = new List<double?>();
        string? continuation = null;
        for (var page = 0; page < 5; page++)
        {
            var url = $"{BaseUrl}/achievements/player/{Uri.EscapeDataString(_xuid)}/{Uri.EscapeDataString(title.TitleId)}"
                + (continuation == null ? string.Empty : $"?continuationToken={Uri.EscapeDataString(continuation)}");
            using var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var content = Unwrap(document.RootElement);

            if (TryGetProperty(content, "limitType", out _))
                throw new HttpRequestException("Xbox Live rate-limited the achievements lookup.");
            if (!TryGetProperty(content, "achievements", out var achievements) || achievements.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException("OpenXBL did not return an achievements list.");

            foreach (var achievement in achievements.EnumerateArray())
            {
                set.Total++;
                rates.Add(GetRarity(achievement));
                if ("Achieved".Equals(GetString(achievement, "progressState"), StringComparison.OrdinalIgnoreCase))
                    set.Unlocked++;
            }
            set.Unlocks.AddRange(achievements.EnumerateArray().Select(ToUnlock).OfType<AchievementUnlock>());

            continuation = TryGetProperty(content, "pagingInfo", out var paging) ? GetString(paging, "continuationToken") : null;
            if (string.IsNullOrEmpty(continuation))
                break;
        }

        // Five pages cover any real title; a list cut short has no reliable size.
        if (!string.IsNullOrEmpty(continuation))
            set.Total = null;
        set.AverageCompletion = AchievementSet.Mean(rates);
        return set;
    }

    private static double? GetRarity(JsonElement achievement) =>
        TryGetProperty(achievement, "rarity", out var rarity)
        && TryGetProperty(rarity, "currentPercentage", out var percentage) && percentage.ValueKind == JsonValueKind.Number
            ? percentage.GetDouble()
            : null;

    private static AchievementUnlock? ToUnlock(JsonElement achievement)
    {
        if (!"Achieved".Equals(GetString(achievement, "progressState"), StringComparison.OrdinalIgnoreCase)
            || !TryGetProperty(achievement, "progression", out var progression)
            || !DateTime.TryParse(GetString(progression, "timeUnlocked"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var unlockedAt)
            || unlockedAt.Year < 2000)
            return null;

        var id = GetString(achievement, "id");
        if (string.IsNullOrWhiteSpace(id))
            return null;

        int? gamerscore = null;
        if (TryGetProperty(achievement, "rewards", out var rewards) && rewards.ValueKind == JsonValueKind.Array)
        {
            gamerscore = rewards.EnumerateArray()
                .Where(reward => "Gamerscore".Equals(GetString(reward, "type"), StringComparison.OrdinalIgnoreCase))
                .Select(reward => GetInt(reward, "value"))
                .FirstOrDefault(value => value.HasValue);
        }

        string? icon = null;
        if (TryGetProperty(achievement, "mediaAssets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            icon = assets.EnumerateArray().Select(asset => GetString(asset, "url")).FirstOrDefault(url => !string.IsNullOrWhiteSpace(url));

        return new AchievementUnlock
        {
            AchievementId = id,
            Name = GetString(achievement, "name"),
            IconUrl = icon,
            UnlockedAt = unlockedAt,
            RarityPercent = GetRarity(achievement),
            Gamerscore = gamerscore
        };
    }

    private static ActivityEntry? ToEntry(JsonElement title)
    {
        var titleId = GetString(title, "titleId");
        var name = GetString(title, "name");
        var type = GetString(title, "type");

        // Keep games only, in case apps (Netflix, YouTube, ...) show up in the history.
        if (string.IsNullOrWhiteSpace(titleId) || string.IsNullOrWhiteSpace(name) || (type != null && !type.Equals("Game", StringComparison.OrdinalIgnoreCase)))
            return null;

        if (IsNonXboxPcGame(title))
            return null;

        if (!TryGetProperty(title, "titleHistory", out var titleHistory)
            || !DateTime.TryParse(GetString(titleHistory, "lastTimePlayed"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var lastPlayed))
            return null;

        return new ActivityEntry
        {
            Platform = ActivityPlatform.Xbox,
            TitleId = titleId,
            Title = name,
            ImageUrls = GetImageUrls(title),
            LastPlayed = lastPlayed,
            RecentMinutes = null,
            LifetimeMinutes = null
        };
    }

    /// <summary>
    /// The Xbox PC app records any PC game it sees running (Steam, Battle.net, Riot, ...) as a
    /// "Win32" title. Those are not Xbox games, often duplicate Steam entries and never have
    /// Xbox stats, so drop titles whose only device is Win32. Store and Game Pass PC games
    /// report "PC" instead and are kept.
    /// </summary>
    private static bool IsNonXboxPcGame(JsonElement title)
    {
        if (!TryGetProperty(title, "devices", out var devices) || devices.ValueKind != JsonValueKind.Array)
            return false;

        var names = devices.EnumerateArray()
            .Where(device => device.ValueKind == JsonValueKind.String)
            .Select(device => device.GetString())
            .ToList();

        return names.Count > 0 && names.All(device => "Win32".Equals(device, StringComparison.OrdinalIgnoreCase));
    }

    private static List<string> GetImageUrls(JsonElement title)
    {
        var urls = new List<string>();

        var displayImage = GetString(title, "displayImage");
        if (!string.IsNullOrWhiteSpace(displayImage))
            urls.Add(displayImage);

        if (TryGetProperty(title, "images", out var images) && images.ValueKind == JsonValueKind.Array)
        {
            urls.AddRange(images.EnumerateArray()
                .OrderBy(image => GetImageTypeRank(GetString(image, "type")))
                .Select(image => GetString(image, "url"))
                .OfType<string>()
                .Where(url => url.Length > 0));
        }

        return urls
            .Select(ToHttps)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Most cover URLs are plain http, which citr0s.com would block as mixed content.
    /// images-eds.xboxlive.com has no valid certificate for https; its https twin is images-eds-ssl.
    /// </summary>
    public static string ToHttps(string url)
    {
        const string insecureXboxImages = "http://images-eds.xboxlive.com/";
        if (url.StartsWith(insecureXboxImages, StringComparison.OrdinalIgnoreCase))
            return "https://images-eds-ssl.xboxlive.com/" + url[insecureXboxImages.Length..];

        return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "https://" + url["http://".Length..] : url;
    }

    private static int GetImageTypeRank(string? type) => type?.ToLowerInvariant() switch
    {
        "boxart" => 0,
        "poster" => 1,
        "tile" => 2,
        _ => 3
    };

    /// <summary>Fills LifetimeMinutes from the MinutesPlayed stat. A failure here is logged and leaves the minutes unknown; returns whether it worked.</summary>
    private async Task<bool> FillLifetimeMinutes(HttpClient client, string xuid, List<ActivityEntry> entries, CancellationToken cancellationToken)
    {
        try
        {
            var request = new
            {
                xuids = new[] { xuid },
                stats = entries.Select(entry => new { name = MinutesPlayedStat, titleId = entry.TitleId }).ToArray()
            };

            using var response = await client.PostAsJsonAsync($"{BaseUrl}/player/stats", request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

            var content = Unwrap(document.RootElement);
            // Xbox Live's throttle reply comes back as a 200 without any stats.
            if (!TryGetProperty(content, "statlistscollection", out _))
            {
                _logger.LogWarning("OpenXBL returned no Xbox minutes played (possibly rate-limited); they stay unknown for this poll.");
                return false;
            }

            var minutesByTitle = ReadMinutesPlayed(content);
            foreach (var entry in entries)
            {
                if (minutesByTitle.TryGetValue(entry.TitleId, out var minutes))
                    entry.LifetimeMinutes = minutes;
            }

            return true;
        }
        catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException) && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Reading Xbox minutes played failed; showing last-played dates only.");
            return false;
        }
    }

    private static Dictionary<string, int> ReadMinutesPlayed(JsonElement root)
    {
        var minutes = new Dictionary<string, int>();
        if (!TryGetProperty(root, "statlistscollection", out var collections) || collections.ValueKind != JsonValueKind.Array)
            return minutes;

        foreach (var collection in collections.EnumerateArray())
        {
            if (!TryGetProperty(collection, "stats", out var stats) || stats.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var stat in stats.EnumerateArray())
            {
                var titleId = GetString(stat, "titleid");
                if (titleId == null || !MinutesPlayedStat.Equals(GetString(stat, "name"), StringComparison.OrdinalIgnoreCase))
                    continue;

                // Titles that do not track the stat come back without a value.
                if (int.TryParse(GetString(stat, "value"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= 0)
                    minutes[titleId] = value;
            }
        }

        return minutes;
    }

    private static JsonElement Unwrap(JsonElement root)
    {
        return TryGetProperty(root, "content", out var content) && content.ValueKind == JsonValueKind.Object ? content : root;
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    private static int? GetInt(JsonElement element, string name)
    {
        return int.TryParse(GetString(element, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private static string? GetString(JsonElement element, string name)
    {
        if (!TryGetProperty(element, name, out var value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }
}
