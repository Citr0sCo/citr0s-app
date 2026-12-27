using System.Text.Json;
using Citr0sApp.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Looks up how long Steam owners play each Steam game played since last year, from SteamSpy's
/// estimates (SteamDB has no API and does not allow scraping). SteamSpy asks for at most one
/// request a second, so a few games are looked up per poll and each is refreshed monthly.
/// Xbox and PlayStation publish no such figures.
/// </summary>
public sealed class CommunityPlaytimeLookup
{
    public const int LookupsPerPoll = 3;
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(30);
    public static readonly TimeSpan RetryAfterFailure = TimeSpan.FromDays(1);

    private const string SteamSpyUrl = "https://steamspy.com/api.php";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<CommunityPlaytimeLookup> _logger;

    public CommunityPlaytimeLookup(IHttpClientFactory httpClientFactory, ILogger<CommunityPlaytimeLookup> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <summary>The pause between two requests; SteamSpy allows one a second.</summary>
    public TimeSpan RequestGap { get; init; } = TimeSpan.FromSeconds(1);

    public async Task FillMissing(DatabaseContext context, DateTime now, CancellationToken cancellationToken)
    {
        var refreshBefore = now - RefreshAfter;
        var played = context.TitlePlayYears
            .Where(row => row.Platform == ActivityPlatform.Steam)
            .Select(row => row.TitleId);
        var titles = await context.GameTitles
            .Where(title => title.Platform == ActivityPlatform.Steam && played.Contains(title.TitleId))
            .Where(title => title.CommunityCheckedAt == null || title.CommunityCheckedAt < refreshBefore)
            .OrderBy(title => title.CommunityCheckedAt)
            .Take(LookupsPerPoll)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (titles.Count == 0)
            return;

        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(15);

        for (var index = 0; index < titles.Count; index++)
        {
            var title = titles[index];
            if (index > 0)
                await Task.Delay(RequestGap, cancellationToken).ConfigureAwait(false);

            try
            {
                var (average, median) = await GetPlaytime(client, title.TitleId, cancellationToken).ConfigureAwait(false);
                title.CommunityAverageMinutes = average;
                title.CommunityMedianMinutes = median;
                title.CommunityCheckedAt = now;
            }
            catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException) && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(exception, "Looking up community playtime for Steam title {Title} ({TitleId}) failed; retrying tomorrow.", title.Title, title.TitleId);
                // Due again once the failure wait is over, not after a whole month.
                title.CommunityCheckedAt = now - RefreshAfter + RetryAfterFailure;
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// SteamSpy app details: <c>{"appid":1145350,"average_forever":2563,"median_forever":1280}</c>, in minutes.
    /// Games it has no sample for answer zeros, which are kept as unknown.
    /// </summary>
    private static async Task<(int? Average, int? Median)> GetPlaytime(HttpClient client, string appId, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync($"{SteamSpyUrl}?request=appdetails&appid={Uri.EscapeDataString(appId)}", cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        static int? Minutes(JsonElement root, string name) =>
            root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var minutes) && minutes > 0
                ? minutes
                : null;

        return (Minutes(document.RootElement, "average_forever"), Minutes(document.RootElement, "median_forever"));
    }
}
