using System.Text.Json;
using Citr0sApp.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Looks up genres for Steam and Xbox titles from their public stores (PSN titles arrive with
/// genres in the game list), and wide artwork for Xbox titles, whose title history has none. Runs a few lookups per poll so the stores are never hammered; a
/// lookup that finds nothing is retried after a week.
/// </summary>
public sealed class GenreLookup
{
    public const int LookupsPerPoll = 5;
    public static readonly TimeSpan RetryAfter = TimeSpan.FromDays(7);

    private const string SteamStoreUrl = "https://store.steampowered.com/api/appdetails";
    private const string XboxCatalogUrl = "https://displaycatalog.mp.microsoft.com/v7.0/products/lookup";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<GenreLookup> _logger;

    public GenreLookup(IHttpClientFactory httpClientFactory, ILogger<GenreLookup> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task FillMissing(DatabaseContext context, DateTime now, CancellationToken cancellationToken)
    {
        var retryBefore = now - RetryAfter;
        var titles = await context.GameTitles
            .Where(title => (title.Genres == null && title.Platform == ActivityPlatform.Steam)
                || (title.Platform == ActivityPlatform.Xbox && (title.Genres == null || title.ArtUrl == null)))
            .Where(title => title.GenresCheckedAt == null || title.GenresCheckedAt < retryBefore)
            .OrderBy(title => title.GenresCheckedAt)
            .Take(LookupsPerPoll)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (titles.Count == 0)
            return;

        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(15);

        foreach (var title in titles)
        {
            try
            {
                var (genres, artUrl) = title.Platform == ActivityPlatform.Steam
                    ? (await GetSteamGenres(client, title.TitleId, cancellationToken).ConfigureAwait(false), null)
                    : await GetXboxDetails(client, title.TitleId, cancellationToken).ConfigureAwait(false);
                title.ArtUrl = artUrl ?? title.ArtUrl;

                if (genres.Count > 0)
                    title.Genres = string.Join(PlaytimeSnapshotStore.GenreSeparator, genres);
                else
                    _logger.LogInformation("No genres found for {Platform} title {Title} ({TitleId}); retrying in a week.", title.Platform, title.Title, title.TitleId);
            }
            catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException) && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(exception, "Looking up genres for {Platform} title {Title} ({TitleId}) failed; retrying in a week.", title.Platform, title.Title, title.TitleId);
            }

            title.GenresCheckedAt = now;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Steam store: <c>{"&lt;appid&gt;": {"success": true, "data": {"genres": [{"description": "Action"}]}}}</c>.</summary>
    private static async Task<List<string>> GetSteamGenres(HttpClient client, string appId, CancellationToken cancellationToken)
    {
        using var document = await GetJson(client, $"{SteamStoreUrl}?appids={Uri.EscapeDataString(appId)}&filters=genres", cancellationToken).ConfigureAwait(false);
        if (!document.RootElement.TryGetProperty(appId, out var app)
            || !app.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("genres", out var genres) || genres.ValueKind != JsonValueKind.Array)
            return new List<string>();

        return genres.EnumerateArray()
            .Select(genre => genre.TryGetProperty("description", out var description) ? description.GetString() : null)
            .OfType<string>()
            .Where(genre => genre.Length > 0)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Microsoft Store catalogue, looked up by Xbox title ID: genres from <c>Products[0].Properties.Categories</c>,
    /// artwork from <c>Products[0].LocalizedProperties[0].Images</c>.
    /// </summary>
    private static async Task<(List<string> Genres, string? ArtUrl)> GetXboxDetails(HttpClient client, string titleId, CancellationToken cancellationToken)
    {
        var url = $"{XboxCatalogUrl}?value={Uri.EscapeDataString(titleId)}&alternateId=XboxTitleId&market=GB&languages=en-GB&fieldsTemplate=details";
        using var document = await GetJson(client, url, cancellationToken).ConfigureAwait(false);
        if (!document.RootElement.TryGetProperty("Products", out var products) || products.ValueKind != JsonValueKind.Array || products.GetArrayLength() == 0
            || !products[0].TryGetProperty("Properties", out var properties) || properties.ValueKind != JsonValueKind.Object)
            return (new List<string>(), null);

        var genres = new List<string>();
        if (properties.TryGetProperty("Categories", out var categories) && categories.ValueKind == JsonValueKind.Array)
            genres.AddRange(categories.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!));
        if (genres.Count == 0 && properties.TryGetProperty("Category", out var category) && category.ValueKind == JsonValueKind.String)
            genres.Add(category.GetString()!);

        return (genres.Where(genre => genre.Length > 0).Distinct().ToList(), GetXboxArtUrl(products[0]));
    }

    /// <summary>The widest hero image, sized down for a background. Store image links start with "//".</summary>
    private static string? GetXboxArtUrl(JsonElement product)
    {
        if (!product.TryGetProperty("LocalizedProperties", out var localized) || localized.ValueKind != JsonValueKind.Array || localized.GetArrayLength() == 0
            || !localized[0].TryGetProperty("Images", out var images) || images.ValueKind != JsonValueKind.Array)
            return null;

        string[] preference = { "TitledHeroArt", "SuperHeroArt", "BoxArt" };
        var uri = images.EnumerateArray()
            .Select(image => (
                Purpose: image.TryGetProperty("ImagePurpose", out var purpose) ? purpose.GetString() : null,
                Uri: image.TryGetProperty("Uri", out var link) ? link.GetString() : null))
            .Where(image => image.Purpose != null && Array.IndexOf(preference, image.Purpose) >= 0 && !string.IsNullOrWhiteSpace(image.Uri))
            .OrderBy(image => Array.IndexOf(preference, image.Purpose))
            .Select(image => image.Uri!)
            .FirstOrDefault();

        if (uri == null)
            return null;

        var absolute = uri.StartsWith("//", StringComparison.Ordinal) ? "https:" + uri : uri;
        return absolute + (absolute.Contains('?') ? "&" : "?") + "w=960";
    }

    private static async Task<JsonDocument> GetJson(HttpClient client, string url, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
