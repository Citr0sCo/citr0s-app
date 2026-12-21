using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Fills in from IGDB what the platforms do not share about their games: how long a game takes to
/// beat, when it came out and how it is rated, for every platform; and for Nintendo, which shares
/// nothing else, its artwork and genres too (other platforms keep their own, IGDB only filling gaps).
/// Steam games are found by their app ID, which IGDB links; the others by their exact name among
/// IGDB's games for the platform's consoles, and left alone when nothing matches exactly. A few
/// games are looked up per poll, the never-checked and most recently played first; matches are
/// refreshed monthly, misses retried weekly.
/// </summary>
public sealed class IgdbLookup
{
    public const int LookupsPerPoll = 10;
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(30);
    public static readonly TimeSpan RetryAfterMiss = TimeSpan.FromDays(7);
    public static readonly TimeSpan RetryAfterFailure = TimeSpan.FromDays(1);

    /// <summary>IGDB's external game source for Steam, whose uid is the Steam app ID.</summary>
    private const int SteamSource = 1;

    /// <summary>
    /// IGDB's platform IDs to search per platform: Switch and Switch 2; PlayStation 4 and 5; Xbox
    /// 360, One and Series X|S. Not Windows: "Call of Duty®" on Xbox would match the 2003 PC game.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> SearchPlatforms = new Dictionary<string, string>
    {
        [ActivityPlatform.Nintendo] = "130,508",
        [ActivityPlatform.Psn] = "48,167",
        [ActivityPlatform.Xbox] = "12,49,169"
    };

    /// <summary>
    /// IGDB game types that are a whole game: main game, remake, remaster, expanded game and port.
    /// Leaves out DLC, bundles, mods and the like, which often share a game's name.
    /// </summary>
    public const string WholeGameTypes = "0,8,9,10,11";

    private const string GameFields = "fields id,name,game_type,parent_game,first_release_date,total_rating,total_rating_count,genres.name,artworks.image_id,screenshots.image_id,alternative_names.name;";

    /// <summary>Remasters, expanded games and ports play like the game they come from, so its time to beat can stand in.</summary>
    private static readonly int[] SameGameTypes = { 9, 10, 11 };

    private const string ImageUrl = "https://images.igdb.com/igdb/image/upload/t_1080p/{0}.jpg";

    private readonly IgdbClient _client;
    private readonly ILogger<IgdbLookup> _logger;

    public IgdbLookup(IgdbClient client, ILogger<IgdbLookup> logger)
    {
        _client = client;
        _logger = logger;
    }

    /// <summary>The pause between two games' lookups; IGDB allows four requests a second.</summary>
    public TimeSpan RequestGap { get; init; } = TimeSpan.FromMilliseconds(750);

    public async Task FillMissing(DatabaseContext context, DateTime now, CancellationToken cancellationToken)
    {
        if (!_client.IsConfigured)
            return;

        var refreshBefore = now - RefreshAfter;
        var retryBefore = now - RetryAfterMiss;
        var titles = await context.GameTitles
            .Where(title => title.IgdbCheckedAt == null
                || (title.IgdbId == null ? title.IgdbCheckedAt <= retryBefore : title.IgdbCheckedAt <= refreshBefore))
            .OrderBy(title => title.IgdbCheckedAt)
            .ThenByDescending(title => title.LastSeenAt)
            .Take(LookupsPerPoll)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        for (var index = 0; index < titles.Count; index++)
        {
            var title = titles[index];
            if (index > 0 && RequestGap > TimeSpan.Zero)
                await Task.Delay(RequestGap, cancellationToken).ConfigureAwait(false);

            try
            {
                var game = await Find(title, cancellationToken).ConfigureAwait(false);
                if (game == null)
                    _logger.LogInformation("IGDB has no {Platform} game matching {Title}; retrying in a week.", title.Platform, title.Title);
                else
                    Apply(title, game);
                title.IgdbCheckedAt = now;
            }
            catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException or IgdbAuthException) && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(exception, "Looking up {Platform} title {Title} on IGDB failed; retrying tomorrow.", title.Platform, title.Title);
                // Due again in a day, whichever wait applies to the title.
                title.IgdbCheckedAt = now - (title.IgdbId == null ? RetryAfterMiss : RefreshAfter) + RetryAfterFailure;
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// What was found replaces what was there and what was not found leaves the old value; except
    /// that artwork and genres only fill gaps on platforms with their own (all but Nintendo).
    /// </summary>
    public static void Apply(GameTitleRecord title, IgdbGame game)
    {
        var fillsEverything = title.Platform == ActivityPlatform.Nintendo;
        title.IgdbId = game.Id;
        if (game.Genres.Count > 0 && (fillsEverything || title.Genres == null))
            title.Genres = string.Join(PlaytimeSnapshotStore.GenreSeparator, game.Genres);
        if (game.ArtImageId != null && (fillsEverything || title.ArtUrl == null))
            title.ArtUrl = string.Format(ImageUrl, game.ArtImageId);
        if (game.ReleaseDate is { } released)
            title.ReleaseDate = released;
        if (game.Rating is { } rating)
        {
            title.IgdbRating = rating;
            title.IgdbRatingCount = game.RatingCount;
        }
        if (game.TimeToBeat is { } timeToBeat)
        {
            title.TimeToBeatMainMinutes = timeToBeat.MainMinutes;
            title.TimeToBeatExtrasMinutes = timeToBeat.ExtrasMinutes;
            title.TimeToBeatCompletionistMinutes = timeToBeat.CompletionistMinutes;
            title.TimeToBeatSubmissions = timeToBeat.Submissions;
        }
    }

    private async Task<IgdbCandidate?> FindCandidate(GameTitleRecord title, CancellationToken cancellationToken)
    {
        if (title.Platform == ActivityPlatform.Steam)
        {
            var appId = new string(title.TitleId.Where(char.IsDigit).ToArray());
            if (appId.Length == 0)
                return null;

            using var links = await _client.Query("external_games",
                $"fields game; where external_game_source = {SteamSource} & uid = \"{appId}\"; limit 1;",
                cancellationToken).ConfigureAwait(false);
            var gameId = links.RootElement.ValueKind == JsonValueKind.Array && links.RootElement.GetArrayLength() > 0
                && links.RootElement[0].TryGetProperty("game", out var game) && game.TryGetInt64(out var id) ? id : (long?)null;
            if (gameId == null)
                return null;

            using var games = await _client.Query("games", $"{GameFields} where id = {gameId};", cancellationToken).ConfigureAwait(false);
            return games.RootElement.ValueKind == JsonValueKind.Array && games.RootElement.GetArrayLength() > 0 ? Read(games.RootElement[0]) : null;
        }

        if (!SearchPlatforms.TryGetValue(title.Platform, out var platforms))
            return null;

        // Quotes would end the search string; trademark signs, accents and "PS4 & PS5" do not help the search.
        var search = new string(SearchName(title.Title).Where(character => character != '"' && character != '\\').ToArray()).Trim();
        if (search.Length == 0)
            return null;

        using var results = await _client.Query("games",
            $"search \"{search}\"; {GameFields} where platforms = ({platforms}) & game_type = ({WholeGameTypes}); limit 20;",
            cancellationToken).ConfigureAwait(false);
        return Choose(title.Title, results.RootElement);
    }

    private async Task<IgdbGame?> Find(GameTitleRecord title, CancellationToken cancellationToken)
    {
        var candidate = await FindCandidate(title, cancellationToken).ConfigureAwait(false);
        if (candidate == null)
            return null;

        var ids = new List<long> { candidate.Id };
        if (candidate.ParentId is { } parent && SameGameTypes.Contains(candidate.GameType))
            ids.Add(parent);
        using var times = await _client.Query("game_time_to_beats",
            $"fields game_id,hastily,normally,completely,count; where game_id = ({string.Join(',', ids)});",
            cancellationToken).ConfigureAwait(false);
        var timeToBeat = ids.Select(id => ReadTimeToBeat(times.RootElement, id)).FirstOrDefault(item => item != null);

        return new IgdbGame(candidate.Id, candidate.Genres, candidate.ArtImageId, timeToBeat, candidate.ReleaseDate, candidate.Rating, candidate.RatingCount);
    }

    /// <summary>
    /// The game whose name matches exactly (letters and digits only, any case), a main game before
    /// a remake or port of the same name. Null when no name matches: a near miss is often another game.
    /// </summary>
    public static IgdbCandidate? Choose(string title, JsonElement games)
    {
        var wanted = MatchName(title);
        if (games.ValueKind != JsonValueKind.Array || wanted.Length == 0)
            return null;

        var named = games.EnumerateArray().Where(game => Names(game).Any(name => MatchName(name) == wanted)).ToList();
        // Its own name before another of its names ("Alan Wake 2" is the main game "Alan Wake II"'s other name).
        return named
            .OrderBy(game => game.TryGetProperty("name", out var name) && MatchName(name.GetString() ?? string.Empty) == wanted ? 0 : 1)
            .ThenBy(game => game.TryGetProperty("game_type", out var type) && type.ValueKind == JsonValueKind.Number && type.GetInt32() == 0 ? 0 : 1)
            .Select(Read)
            .FirstOrDefault();
    }

    /// <summary>A game's name and the other names IGDB knows it by.</summary>
    private static IEnumerable<string> Names(JsonElement game)
    {
        if (game.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String)
            yield return name.GetString()!;
        if (game.TryGetProperty("alternative_names", out var others) && others.ValueKind == JsonValueKind.Array)
            foreach (var other in others.EnumerateArray())
                if (other.TryGetProperty("name", out var otherName) && otherName.ValueKind == JsonValueKind.String)
                    yield return otherName.GetString()!;
    }

    /// <summary>
    /// The title as IGDB would spell it: no trademark signs or accents ("Ghost of Yōtei" is "Ghost of Yotei"),
    /// and no "PS4™ & PS5™" that PlayStation adds to games sold for both.
    /// </summary>
    public static string SearchName(string title)
    {
        var plain = new string(title.Normalize(NormalizationForm.FormD)
            .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark && !char.IsSymbol(character))
            .ToArray()).Normalize(NormalizationForm.FormC);
        return Regex.Replace(plain, @"(\s*[-–:&,]?\s*\bPS[45]\b)+\s*$", string.Empty, RegexOptions.IgnoreCase).Trim();
    }

    private static string MatchName(string title) => TitleNames.ForMatching(SearchName(title));

    private static IgdbCandidate Read(JsonElement game)
    {
        var genres = game.TryGetProperty("genres", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(genre => genre.TryGetProperty("name", out var name) ? name.GetString() : null).OfType<string>().Where(name => name.Length > 0).Distinct().ToList()
            : new List<string>();
        var released = game.TryGetProperty("first_release_date", out var date) && date.TryGetInt64(out var seconds)
            ? DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime)
            : (DateOnly?)null;
        var ratingCount = game.TryGetProperty("total_rating_count", out var count) && count.TryGetInt32(out var votes) ? votes : 0;
        var rating = ratingCount > 0 && game.TryGetProperty("total_rating", out var score) && score.TryGetDouble(out var value)
            ? (int)Math.Round(value)
            : (int?)null;

        return new IgdbCandidate(
            game.GetProperty("id").GetInt64(),
            game.TryGetProperty("game_type", out var gameType) && gameType.TryGetInt32(out var typeValue) ? typeValue : 0,
            game.TryGetProperty("parent_game", out var parent) && parent.TryGetInt64(out var parentId) ? parentId : null,
            genres,
            FirstImage(game, "artworks") ?? FirstImage(game, "screenshots"),
            released,
            rating,
            rating == null ? null : ratingCount);
    }

    private static string? FirstImage(JsonElement game, string property) =>
        game.TryGetProperty(property, out var images) && images.ValueKind == JsonValueKind.Array
            ? images.EnumerateArray().Select(image => image.TryGetProperty("image_id", out var id) ? id.GetString() : null).FirstOrDefault(id => !string.IsNullOrEmpty(id))
            : null;

    /// <summary>IGDB's times are in seconds: hastily (main story), normally (with extras), completely (100%).</summary>
    public static IgdbTimeToBeat? ReadTimeToBeat(JsonElement times, long gameId)
    {
        if (times.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var time in times.EnumerateArray())
        {
            if (!time.TryGetProperty("game_id", out var id) || !id.TryGetInt64(out var value) || value != gameId)
                continue;

            int? Minutes(string name) => time.TryGetProperty(name, out var seconds) && seconds.TryGetInt64(out var count) && count > 0
                ? (int)Math.Round(count / 60.0)
                : null;
            var result = new IgdbTimeToBeat(Minutes("hastily"), Minutes("normally"), Minutes("completely"),
                time.TryGetProperty("count", out var submissions) && submissions.TryGetInt32(out var number) ? number : 0);
            return result.MainMinutes == null && result.ExtrasMinutes == null && result.CompletionistMinutes == null ? null : result;
        }

        return null;
    }
}

public sealed record IgdbCandidate(long Id, int GameType, long? ParentId, List<string> Genres, string? ArtImageId, DateOnly? ReleaseDate, int? Rating, int? RatingCount);

public sealed record IgdbGame(long Id, List<string> Genres, string? ArtImageId, IgdbTimeToBeat? TimeToBeat, DateOnly? ReleaseDate = null, int? Rating = null, int? RatingCount = null);

public sealed record IgdbTimeToBeat(int? MainMinutes, int? ExtrasMinutes, int? CompletionistMinutes, int Submissions);
