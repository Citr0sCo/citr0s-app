using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Reads the key owner's Xbox title history through OpenXBL (https://xbl.io). Lifetime minutes
/// come from the "MinutesPlayed" stat, which some titles do not publish: those entries keep
/// LifetimeMinutes null and the dashboard shows their last-played date instead.
/// OpenXBL wraps Xbox Live's response as <c>{"content": {...}, "code": 200}</c>.
/// Each poll makes 3 requests: title history, minutes played and the account (gamertag, gamerscore).
/// </summary>
public sealed class XboxActivityProvider : IActivityProvider
{
    private const string BaseUrl = "https://xbl.io/api/v2";
    private const string MinutesPlayedStat = "MinutesPlayed";
    private const int MaxTitles = 10;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<XboxActivityProvider> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly string? _apiKey;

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
        if (!TryGetProperty(historyContent, "titles", out var titles) || titles.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("OpenXBL did not return a titles list.");

        var since = _timeProvider.GetUtcNow().UtcDateTime - RecentPlaytimeCalculator.Window;
        var games = titles.EnumerateArray()
            .Select(ToEntry)
            .OfType<ActivityEntry>()
            .ToList();
        var played = games
            .Where(entry => entry.LastPlayed >= since)
            .OrderByDescending(entry => entry.LastPlayed)
            .ToList();

        // One stats request covers every recently played title, so history is not limited to the feed.
        if (played.Count > 0 && !string.IsNullOrWhiteSpace(xuid))
            await FillLifetimeMinutes(client, xuid, played, cancellationToken).ConfigureAwait(false);

        var account = await GetAccount(client, cancellationToken).ConfigureAwait(false);

        return new ActivityPollResult
        {
            Entries = played.Take(MaxTitles).ToList(),
            Played = played,
            Profile = account?.Profile,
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
            var profile = string.IsNullOrWhiteSpace(gamertag)
                ? null
                : new PlatformProfile { Name = gamertag, Url = $"https://www.xbox.com/en-US/play/user/{Uri.EscapeDataString(gamertag)}" };
            int? gamerscore = int.TryParse(Setting("Gamerscore"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var score) ? score : null;

            return (profile, gamerscore);
        }
        catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException) && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Reading the Xbox account failed; the profile link and gamerscore keep their last known values.");
            return null;
        }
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

    /// <summary>Fills LifetimeMinutes from the MinutesPlayed stat. A failure here is logged and leaves the minutes unknown.</summary>
    private async Task FillLifetimeMinutes(HttpClient client, string xuid, List<ActivityEntry> entries, CancellationToken cancellationToken)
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

            var minutesByTitle = ReadMinutesPlayed(Unwrap(document.RootElement));
            foreach (var entry in entries)
            {
                if (minutesByTitle.TryGetValue(entry.TitleId, out var minutes))
                    entry.LifetimeMinutes = minutes;
            }
        }
        catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException) && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Reading Xbox minutes played failed; showing last-played dates only.");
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
