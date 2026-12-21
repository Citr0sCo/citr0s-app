using System.Text.Json;
using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Fills in what Nintendo does not share about its games, from IGDB: wide artwork, genres and how
/// long the game takes to beat. IGDB has no Nintendo store IDs, so a game is matched by its exact
/// name among IGDB's Switch and Switch 2 games, and left alone when nothing matches exactly. A few
/// games are looked up per poll; matches are refreshed monthly, misses retried weekly.
/// </summary>
public sealed class IgdbLookup
{
    public const int LookupsPerPoll = 3;
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(30);
    public static readonly TimeSpan RetryAfterMiss = TimeSpan.FromDays(7);
    public static readonly TimeSpan RetryAfterFailure = TimeSpan.FromDays(1);

    /// <summary>IGDB's platform IDs for the Nintendo Switch and Nintendo Switch 2.</summary>
    public const string SwitchPlatforms = "130,508";

    /// <summary>
    /// IGDB game types that are a whole game: main game, remake, remaster, expanded game and port.
    /// Leaves out DLC, bundles, mods and the like, which often share a game's name.
    /// </summary>
    public const string WholeGameTypes = "0,8,9,10,11";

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

    public async Task FillMissing(DatabaseContext context, DateTime now, CancellationToken cancellationToken)
    {
        if (!_client.IsConfigured)
            return;

        var refreshBefore = now - RefreshAfter;
        var retryBefore = now - RetryAfterMiss;
        var titles = await context.GameTitles
            .Where(title => title.Platform == ActivityPlatform.Nintendo)
            .Where(title => title.IgdbCheckedAt == null
                || (title.IgdbId == null ? title.IgdbCheckedAt <= retryBefore : title.IgdbCheckedAt <= refreshBefore))
            .OrderBy(title => title.IgdbCheckedAt)
            .Take(LookupsPerPoll)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var title in titles)
        {
            try
            {
                var game = await Find(title.Title, cancellationToken).ConfigureAwait(false);
                if (game == null)
                    _logger.LogInformation("IGDB has no Switch game named {Title}; retrying in a week.", title.Title);
                else
                    Apply(title, game);
                title.IgdbCheckedAt = now;
            }
            catch (Exception exception) when ((exception is HttpRequestException or JsonException or TaskCanceledException or IgdbAuthException) && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(exception, "Looking up {Title} on IGDB failed; retrying tomorrow.", title.Title);
                // Due again in a day, whichever wait applies to the title.
                title.IgdbCheckedAt = now - (title.IgdbId == null ? RetryAfterMiss : RefreshAfter) + RetryAfterFailure;
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>What was found replaces what was there; what was not found leaves the old value.</summary>
    public static void Apply(GameTitleRecord title, IgdbGame game)
    {
        title.IgdbId = game.Id;
        if (game.Genres.Count > 0)
            title.Genres = string.Join(PlaytimeSnapshotStore.GenreSeparator, game.Genres);
        if (game.ArtImageId != null)
            title.ArtUrl = string.Format(ImageUrl, game.ArtImageId);
        if (game.TimeToBeat is { } timeToBeat)
        {
            title.TimeToBeatMainMinutes = timeToBeat.MainMinutes;
            title.TimeToBeatExtrasMinutes = timeToBeat.ExtrasMinutes;
            title.TimeToBeatCompletionistMinutes = timeToBeat.CompletionistMinutes;
            title.TimeToBeatSubmissions = timeToBeat.Submissions;
        }
    }

    private async Task<IgdbGame?> Find(string title, CancellationToken cancellationToken)
    {
        // Quotes would end the search string; trademark signs and the like do not help the search.
        var search = new string(title.Where(character => character != '"' && character != '\\' && !char.IsSymbol(character)).ToArray()).Trim();
        if (search.Length == 0)
            return null;

        using var games = await _client.Query("games",
            $"search \"{search}\"; fields id,name,game_type,parent_game,genres.name,artworks.image_id,screenshots.image_id; " +
            $"where platforms = ({SwitchPlatforms}) & game_type = ({WholeGameTypes}); limit 20;",
            cancellationToken).ConfigureAwait(false);
        var candidate = Choose(title, games.RootElement);
        if (candidate == null)
            return null;

        var ids = new List<long> { candidate.Value.Id };
        if (candidate.Value.ParentId is { } parent && SameGameTypes.Contains(candidate.Value.GameType))
            ids.Add(parent);
        using var times = await _client.Query("game_time_to_beats",
            $"fields game_id,hastily,normally,completely,count; where game_id = ({string.Join(',', ids)});",
            cancellationToken).ConfigureAwait(false);
        var timeToBeat = ids.Select(id => ReadTimeToBeat(times.RootElement, id)).FirstOrDefault(item => item != null);

        return new IgdbGame(candidate.Value.Id, candidate.Value.Genres, candidate.Value.ArtImageId, timeToBeat);
    }

    /// <summary>
    /// The game whose name matches exactly (letters and digits only, any case), a main game before
    /// a remake or port of the same name. Null when no name matches: a near miss is often another game.
    /// </summary>
    public static (long Id, int GameType, long? ParentId, List<string> Genres, string? ArtImageId)? Choose(string title, JsonElement games)
    {
        if (games.ValueKind != JsonValueKind.Array)
            return null;

        var wanted = TitleNames.ForMatching(title);
        var match = games.EnumerateArray()
            .Where(game => game.TryGetProperty("name", out var name) && TitleNames.ForMatching(name.GetString() ?? string.Empty) == wanted)
            .Select(game => (Game: game, Type: game.TryGetProperty("game_type", out var type) && type.TryGetInt32(out var value) ? value : 0))
            .OrderBy(item => item.Type == 0 ? 0 : 1)
            .Select(item => (JsonElement?)item.Game)
            .FirstOrDefault();
        if (match is not { } game || wanted.Length == 0)
            return null;

        var genres = game.TryGetProperty("genres", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(genre => genre.TryGetProperty("name", out var name) ? name.GetString() : null).OfType<string>().Where(name => name.Length > 0).Distinct().ToList()
            : new List<string>();

        return (
            game.GetProperty("id").GetInt64(),
            game.TryGetProperty("game_type", out var gameType) && gameType.TryGetInt32(out var typeValue) ? typeValue : 0,
            game.TryGetProperty("parent_game", out var parent) && parent.TryGetInt64(out var parentId) ? parentId : null,
            genres,
            FirstImage(game, "artworks") ?? FirstImage(game, "screenshots"));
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

public sealed record IgdbGame(long Id, List<string> Genres, string? ArtImageId, IgdbTimeToBeat? TimeToBeat);

public sealed record IgdbTimeToBeat(int? MainMinutes, int? ExtrasMinutes, int? CompletionistMinutes, int Submissions);
