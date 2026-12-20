using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Xml;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Reads the owner's recently played PS4/PS5 games from the PlayStation app's game list endpoint.
/// It reports lifetime play duration per title (PS3/Vita are not covered); two-week minutes are
/// derived from playtime snapshots.
/// </summary>
public sealed class PsnActivityProvider : IActivityProvider
{
    private const string TitlesUrl = "https://m.np.playstation.com/api/gamelist/v2/users/me/titles?categories=ps4_game,ps5_native_game&limit=50&offset=0";
    private const int MaxTitles = 10;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly PsnAuthClient _auth;
    private readonly TimeProvider _timeProvider;

    public PsnActivityProvider(IHttpClientFactory httpClientFactory, PsnAuthClient auth, TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _auth = auth;
        _timeProvider = timeProvider;
    }

    public string Platform => ActivityPlatform.Psn;

    public bool IsConfigured => _auth.IsConfigured;

    public async Task<List<ActivityEntry>> GetRecentActivity(CancellationToken cancellationToken)
    {
        var body = await GetTitles(cancellationToken).ConfigureAwait(false);
        using var document = JsonDocument.Parse(body);

        if (!document.RootElement.TryGetProperty("titles", out var titles) || titles.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("PSN did not return a titles list.");

        var since = _timeProvider.GetUtcNow().UtcDateTime - RecentPlaytimeCalculator.Window;
        return titles.EnumerateArray()
            .Select(ToEntry)
            .OfType<ActivityEntry>()
            .Where(entry => entry.LastPlayed >= since)
            .OrderByDescending(entry => entry.LastPlayed)
            .Take(MaxTitles)
            .ToList();
    }

    private async Task<string> GetTitles(CancellationToken cancellationToken)
    {
        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);

        // A cached access token can be revoked early: on 401, sign in again once and retry.
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, TitlesUrl);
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
            RecentMinutes = null
        };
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
