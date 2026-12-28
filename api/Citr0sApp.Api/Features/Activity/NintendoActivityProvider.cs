using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Nintendo Switch play activity, read from the (unofficial) Nintendo Switch Parental Controls
/// API: the console must be linked to that app, with or without restrictions. Nintendo only
/// reports minutes per game per day, so each day is saved and the days are added up: playtime
/// counts from when the console was linked, and "last played" is when a poll first saw a day's
/// minutes go up. There are no achievements and no presence, so the profile's status stays unknown.
/// </summary>
public sealed class NintendoActivityProvider : IActivityProvider
{
    public const string BaseUrl = "https://app.lp1.znma.srv.nintendo.net";

    // The Parental Controls app these requests present as; Nintendo turns away versions it no
    // longer supports, so both can be overridden without a release.
    private const string DefaultAppVersion = "2.7.0";
    private const string DefaultAppBuild = "740";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly NintendoAuthClient _auth;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<NintendoActivityProvider> _logger;
    private readonly string? _player;
    private readonly string _appVersion;
    private readonly string _appBuild;

    public NintendoActivityProvider(
        IHttpClientFactory httpClientFactory,
        NintendoAuthClient auth,
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<NintendoActivityProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _auth = auth;
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
        _player = NullIfBlank(Environment.GetEnvironmentVariable("ASPNETCORE_NINTENDO_PLAYER"));
        _appVersion = NullIfBlank(Environment.GetEnvironmentVariable("ASPNETCORE_NINTENDO_APP_VERSION")) ?? DefaultAppVersion;
        _appBuild = NullIfBlank(Environment.GetEnvironmentVariable("ASPNETCORE_NINTENDO_APP_BUILD")) ?? DefaultAppBuild;
    }

    public string Platform => ActivityPlatform.Nintendo;

    public bool IsConfigured => _auth.IsConfigured;

    public async Task<ActivityPollResult> Poll(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        using var devices = await Get("/v3/actions/user/fetchOwnedDevices", cancellationToken).ConfigureAwait(false);
        var deviceIds = devices.RootElement.TryGetProperty("ownedDevices", out var owned)
            ? owned.EnumerateArray().Select(device => device.GetProperty("deviceId").GetString()).OfType<string>().ToList()
            : new List<string>();
        if (deviceIds.Count == 0)
            throw new InvalidOperationException("No console is linked to Nintendo Switch Parental Controls on this account.");

        var days = new List<NintendoDay>();
        foreach (var deviceId in deviceIds)
        {
            using var summaries = await Get($"/v2/actions/playSummary/fetchDailySummaries?deviceId={Uri.EscapeDataString(deviceId)}", cancellationToken).ConfigureAwait(false);
            days.AddRange(NintendoDailySummaries.Parse(summaries.RootElement));
        }

        var player = NintendoDailySummaries.ChoosePlayer(days, _player);
        if (_player != null && player == null && days.Count > 0)
            _logger.LogWarning("No Nintendo player called '{Player}' in the daily summaries; counting every player on the console.", _player);

        var played = NintendoDailySummaries.GamesPerDay(days, player?.PlayerId);

        List<NintendoPlayDayRecord> rows;
        string? currentGame;
        using (var scope = _scopeFactory.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            (rows, currentGame) = await new NintendoPlayDayStore(context).Record(played, now, cancellationToken).ConfigureAwait(false);
        }

        return NintendoPlayDayStore.ToPollResult(rows, player, now, currentGame);
    }

    private async Task<JsonDocument> Get(string path, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var token = await _auth.GetIdToken(cancellationToken).ConfigureAwait(false);
            using var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.TryAddWithoutValidation("User-Agent", $"moon_ANDROID/{_appVersion} (com.nintendo.znma; build:{_appBuild}; ANDROID 34)");
            request.Headers.Add("X-Moon-App-Id", "com.nintendo.znma");
            request.Headers.Add("X-Moon-Os", "ANDROID");
            request.Headers.Add("X-Moon-Os-Version", "34");
            request.Headers.Add("X-Moon-Model", "Pixel 4 XL");
            request.Headers.Add("X-Moon-App-Display-Version", _appVersion);
            request.Headers.Add("X-Moon-App-Internal-Version", _appBuild);
            request.Headers.Add("X-Moon-TimeZone", TimeZoneId());
            request.Headers.Add("X-Moon-Os-Language", "en-GB");
            request.Headers.Add("X-Moon-App-Language", "en-GB");

            var client = _httpClientFactory.CreateClient();
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                _auth.InvalidateToken();
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw new HttpRequestException($"Nintendo Parental Controls returned {(int)response.StatusCode} for {path.Split('?')[0]}: {Truncate(detail, 200)}", null, response.StatusCode);
            }

            return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    private static string TimeZoneId()
    {
        var local = TimeZoneInfo.Local;
        if (local.HasIanaId)
            return local.Id;
        return TimeZoneInfo.TryConvertWindowsIdToIanaId(local.Id, out var iana) ? iana : "Etc/UTC";
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];
}

/// <summary>One console's daily summary, as Nintendo reports it.</summary>
public sealed record NintendoDay(DateOnly Date, int UtcOffsetSeconds, List<NintendoPlayer> Players);

public sealed record NintendoPlayer(string PlayerId, string Nickname, string? ImageUrl, List<NintendoGamePlay> Games);

public sealed record NintendoGamePlay(string TitleId, string Title, string? ImageUrl, string? SmallImageUrl, string? StoreUrl, int Minutes);

/// <summary>A game's minutes on one console-local day, after picking the player and adding up consoles.</summary>
public sealed record NintendoDayPlay(NintendoGamePlay Game, DateOnly Date, int UtcOffsetSeconds);

public static class NintendoDailySummaries
{
    public static List<NintendoDay> Parse(JsonElement root)
    {
        var days = new List<NintendoDay>();
        if (!root.TryGetProperty("dailySummaries", out var summaries) || summaries.ValueKind != JsonValueKind.Array)
            return days;

        foreach (var summary in summaries.EnumerateArray())
        {
            if (!DateOnly.TryParse(String(summary, "date"), out var date))
                continue;

            var offset = summary.TryGetProperty("timeZoneUtcOffsetSeconds", out var offsetValue) && offsetValue.TryGetInt32(out var seconds) ? seconds : 0;
            var players = new List<NintendoPlayer>();
            if (summary.TryGetProperty("players", out var playerList) && playerList.ValueKind == JsonValueKind.Array)
            {
                foreach (var player in playerList.EnumerateArray())
                {
                    var profile = player.TryGetProperty("profile", out var profileValue) ? profileValue : default;
                    var games = new List<NintendoGamePlay>();
                    if (player.TryGetProperty("playedGames", out var gameList) && gameList.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var game in gameList.EnumerateArray())
                        {
                            if (!game.TryGetProperty("meta", out var meta) || String(meta, "applicationId") is not { } titleId)
                                continue;
                            var images = meta.TryGetProperty("imageUri", out var imageValue) && imageValue.ValueKind == JsonValueKind.Object ? imageValue : default;
                            var minutes = game.TryGetProperty("playingTime", out var time) && time.TryGetInt32(out var value) ? value : 0;
                            games.Add(new NintendoGamePlay(
                                titleId.ToUpperInvariant(),
                                String(meta, "title") ?? titleId,
                                String(images, "large") ?? String(images, "medium"),
                                String(images, "small"),
                                String(meta, "shopUri"),
                                minutes));
                        }
                    }

                    players.Add(new NintendoPlayer(
                        String(profile, "playerId") ?? string.Empty,
                        String(profile, "nickname") ?? string.Empty,
                        String(profile, "imageUri"),
                        games));
                }
            }

            days.Add(new NintendoDay(date, offset, players));
        }

        return days;
    }

    /// <summary>
    /// The configured player (by nickname or player ID), or with none configured the only player,
    /// or the one who played most. Null when nobody matches or nothing was played.
    /// </summary>
    public static NintendoPlayer? ChoosePlayer(IEnumerable<NintendoDay> days, string? wanted)
    {
        var newestFirst = days.OrderByDescending(day => day.Date).SelectMany(day => day.Players).Where(player => player.PlayerId != string.Empty).ToList();
        if (wanted != null)
            return newestFirst.FirstOrDefault(player => string.Equals(player.Nickname, wanted, StringComparison.OrdinalIgnoreCase) || player.PlayerId == wanted);

        return newestFirst
            .GroupBy(player => player.PlayerId)
            .OrderByDescending(group => group.Sum(player => player.Games.Sum(game => game.Minutes)))
            .Select(group => group.First())
            .FirstOrDefault();
    }

    /// <summary>Each game's minutes per day for one player (or everyone when null), added up across consoles.</summary>
    public static List<NintendoDayPlay> GamesPerDay(IEnumerable<NintendoDay> days, string? playerId)
    {
        return days
            .SelectMany(day => day.Players
                .Where(player => playerId == null || player.PlayerId == playerId)
                .SelectMany(player => player.Games)
                .Select(game => (Day: day, Game: game)))
            .GroupBy(item => (item.Game.TitleId, item.Day.Date))
            .Select(group =>
            {
                var first = group.First();
                return new NintendoDayPlay(first.Game with { Minutes = group.Sum(item => item.Game.Minutes) }, first.Day.Date, first.Day.UtcOffsetSeconds);
            })
            .ToList();
    }

    private static string? String(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

/// <summary>Saves Nintendo's daily minutes and turns the saved days into the feed.</summary>
public sealed class NintendoPlayDayStore
{
    private const int MaxEntries = 10;

    private sealed record GameTotals(NintendoPlayDayRecord Newest, int Total, int Recent, DateTime LastPlayed);

    private readonly DatabaseContext _context;

    public NintendoPlayDayStore(DatabaseContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Saves each day's minutes, never lowering one (a day can be revised while Nintendo is still
    /// counting it), notes when a day's minutes went up, and returns every saved day plus the
    /// game whose minutes went up for today during this poll (the closest Nintendo gets to presence).
    /// </summary>
    public async Task<(List<NintendoPlayDayRecord> Rows, string? CurrentGame)> Record(IEnumerable<NintendoDayPlay> played, DateTime now, CancellationToken cancellationToken)
    {
        var rows = await _context.NintendoPlayDays.ToListAsync(cancellationToken).ConfigureAwait(false);
        string? currentGame = null;
        foreach (var play in played.Where(play => play.Game.Minutes > 0))
        {
            var row = rows.FirstOrDefault(row => row.TitleId == play.Game.TitleId && row.Date == play.Date);
            var isToday = play.Date == LocalDate(now, play.UtcOffsetSeconds);
            if (row == null)
            {
                row = new NintendoPlayDayRecord { TitleId = play.Game.TitleId, Date = play.Date };
                rows.Add(row);
                _context.NintendoPlayDays.Add(row);
                // A day first seen after it ended was played at some unknown time on it.
                if (isToday)
                {
                    row.LastIncreasedAt = now;
                    currentGame = play.Game.Title;
                }
            }
            else if (play.Game.Minutes > row.Minutes)
            {
                row.LastIncreasedAt = now;
                if (isToday)
                    currentGame = play.Game.Title;
            }

            row.Minutes = Math.Max(row.Minutes, play.Game.Minutes);
            row.UtcOffsetSeconds = play.UtcOffsetSeconds;
            row.Title = play.Game.Title;
            row.ImageUrl = play.Game.ImageUrl ?? row.ImageUrl;
            row.SmallImageUrl = play.Game.SmallImageUrl ?? row.SmallImageUrl;
            row.StoreUrl = play.Game.StoreUrl ?? row.StoreUrl;
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (rows, currentGame);
    }

    /// <summary>
    /// The feed's ten newest games (minutes in the last two weeks, no lifetime: Nintendo has none),
    /// every game played in the last two weeks with its tracked total for the playtime history,
    /// and every game ever seen for the year in review.
    /// </summary>
    public static ActivityPollResult ToPollResult(List<NintendoPlayDayRecord> rows, NintendoPlayer? player, DateTime now, string? currentGame = null)
    {
        var games = rows
            .GroupBy(row => row.TitleId)
            .Select(group =>
            {
                var newest = group.OrderByDescending(row => row.Date).First();
                var windowStart = LocalDate(now, newest.UtcOffsetSeconds).AddDays(-13);
                var recent = group.Where(row => row.Date >= windowStart).Sum(row => row.Minutes);
                return new GameTotals(newest, group.Sum(row => row.Minutes), recent, LastPlayed(newest, now));
            })
            .OrderByDescending(game => game.LastPlayed)
            .ToList();

        // Every entry carries the game's recorded total, marked as tracked as Nintendo has no lifetime
        // figure; recent minutes are always set (0 when none) so they are never derived from snapshots.
        static ActivityEntry Entry(GameTotals game) => new()
        {
            Platform = ActivityPlatform.Nintendo,
            TitleId = game.Newest.TitleId,
            Title = game.Newest.Title,
            ImageUrls = new[] { game.Newest.ImageUrl, game.Newest.SmallImageUrl }.OfType<string>().ToList(),
            StoreUrl = game.Newest.StoreUrl,
            LastPlayed = game.LastPlayed,
            RecentMinutes = game.Recent,
            LifetimeMinutes = game.Total,
            LifetimeIsTracked = true
        };

        var lastPlayed = games.Count > 0 ? games[0].LastPlayed : (DateTime?)null;
        return new ActivityPollResult
        {
            // Nintendo shares no library or lifetime figures: this is what has been recorded since tracking began.
            Library = rows.Count == 0 ? null : new PlatformLibrary
            {
                PlayedCount = games.Count,
                RecentlyActiveCount = games.Count(game => game.Recent > 0),
                TotalPlaytimeMinutes = rows.Sum(row => row.Minutes),
                DaysPlayed = rows.Select(row => row.Date).Distinct().Count(),
                TrackedSince = rows.Min(row => row.Date)
            },
            Entries = games.Take(MaxEntries).Select(Entry).ToList(),
            Played = games.Where(game => game.Recent > 0).Select(Entry).ToList(),
            Titles = games.Select(Entry).ToList(),
            Profile = player == null ? null : new PlatformProfile
            {
                Name = player.Nickname,
                Url = string.Empty,
                AvatarUrl = player.ImageUrl,
                Status = currentGame == null ? null : PresenceStatus.Online,
                CurrentGame = currentGame,
                LastOnline = lastPlayed
            }
        };
    }

    /// <summary>When a poll saw the minutes go up; otherwise the end of that day, as it can have been no later.</summary>
    private static DateTime LastPlayed(NintendoPlayDayRecord row, DateTime now)
    {
        if (row.LastIncreasedAt is { } seen)
            return DateTime.SpecifyKind(seen, DateTimeKind.Utc);

        var endOfDay = row.Date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddSeconds(-row.UtcOffsetSeconds).AddSeconds(-1);
        return endOfDay < now ? endOfDay : now;
    }

    private static DateOnly LocalDate(DateTime utc, int offsetSeconds) => DateOnly.FromDateTime(utc.AddSeconds(offsetSeconds));
}
