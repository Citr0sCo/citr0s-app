using System.Net;
using System.Text;
using System.Text.Json;
using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Citr0sApp.Api.Features.Activity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
public class IgdbLookupTests
{
    private static readonly DateTime Now = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    // Shaped like IGDB's answers for Ocarina of Time on the Switch 2 (a remake of the N64 game).
    private const string Games = """
        [
          {"id": 41826, "name": "The Legend of Zelda: Ocarina of Time - Master Quest", "game_type": 0},
          {"id": 405460, "name": "The Legend of Zelda: Ocarina of Time", "game_type": 8, "parent_game": 1029,
           "genres": [{"id": 9, "name": "Puzzle"}, {"id": 31, "name": "Adventure"}],
           "artworks": [{"id": 1, "image_id": "ar6knj"}], "screenshots": [{"id": 2, "image_id": "sc1"}]}
        ]
        """;
    private const string Times = """[{"id": 9695, "game_id": 405460, "hastily": 108000, "normally": 99600, "completely": 127200, "count": 5}]""";

    private SqliteConnection _connection = null!;
    private ServiceProvider _services = null!;
    private IgdbStub _igdb = null!;

    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _services = new ServiceCollection()
            .AddDbContext<DatabaseContext>(options => options.UseSqlite(_connection))
            .BuildServiceProvider();
        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<DatabaseContext>().Database.EnsureCreated();
        _igdb = new IgdbStub();
        _lookup = null;
    }

    [TearDown]
    public void TearDown()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    [Test]
    public void ChoosesTheGameWithExactlyTheSameNameAndSkipsNearMisses()
    {
        using var games = JsonDocument.Parse(Games);

        var match = IgdbLookup.Choose("The Legend of Zelda™: Ocarina of Time", games.RootElement)!;

        Assert.That((match.Id, match.GameType, match.ParentId, match.ArtImageId), Is.EqualTo((405460L, 8, (long?)1029, "ar6knj")));
        Assert.That(match.Genres, Is.EqualTo(new[] { "Puzzle", "Adventure" }));
        Assert.That(IgdbLookup.Choose("The Legend of Zelda", games.RootElement), Is.Null, "a near miss is often another game");
    }

    [Test]
    public void PrefersTheMainGameAndFallsBackToScreenshotsForArtwork()
    {
        using var games = JsonDocument.Parse("""
            [
              {"id": 2, "name": "Tetris 99", "game_type": 11, "artworks": [{"image_id": "port"}]},
              {"id": 1, "name": "TETRIS 99", "game_type": 0, "screenshots": [{"image_id": "shot"}]}
            ]
            """);

        var match = IgdbLookup.Choose("Tetris 99", games.RootElement)!;

        Assert.That((match.Id, match.ArtImageId), Is.EqualTo((1L, "shot")));
    }

    [Test]
    public void ReadsTheTimeToBeatInMinutes()
    {
        using var times = JsonDocument.Parse(Times);

        Assert.That(IgdbLookup.ReadTimeToBeat(times.RootElement, 405460), Is.EqualTo(new IgdbTimeToBeat(1800, 1660, 2120, 5)));
        Assert.That(IgdbLookup.ReadTimeToBeat(times.RootElement, 1029), Is.Null);
    }

    [Test]
    public async Task FillsInArtworkGenresAndTimeToBeatForNintendoGames()
    {
        Seed(Title(ActivityPlatform.Nintendo, "0400486024DEC000", "The Legend of Zelda: Ocarina of Time"));
        _igdb.Games = Games;
        _igdb.Times = Times;

        await Fill();

        var zelda = Find("0400486024DEC000");
        Assert.That((zelda.IgdbId, zelda.Genres, zelda.ArtUrl), Is.EqualTo(((long?)405460, "Puzzle|Adventure", "https://images.igdb.com/igdb/image/upload/t_1080p/ar6knj.jpg")));
        Assert.That((zelda.TimeToBeatMainMinutes, zelda.TimeToBeatExtrasMinutes, zelda.TimeToBeatCompletionistMinutes, zelda.TimeToBeatSubmissions),
            Is.EqualTo(((int?)1800, (int?)1660, (int?)2120, (int?)5)));
        Assert.That(zelda.IgdbCheckedAt, Is.EqualTo(Now));

        Assert.That(_igdb.Requests[0], Does.StartWith("POST https://id.twitch.tv/oauth2/token"));
        var search = _igdb.Requests.Single(request => request.Contains("/v4/games", StringComparison.Ordinal));
        Assert.That(search, Does.Contain("search \"The Legend of Zelda: Ocarina of Time\"").And.Contain("where platforms = (130,508) & game_type = (0,8,9,10,11)"));
        Assert.That(_igdb.ClientIds.Distinct(), Is.EqualTo(new[] { "client-id" }));
        Assert.That(_igdb.Requests.Count(request => request.Contains("oauth2/token", StringComparison.Ordinal)), Is.EqualTo(1), "the token is reused");
    }

    [TestCase("Ghost of Yōtei", "Ghost of Yotei")]
    [TestCase("It Takes Two  PS4™ & PS5™", "It Takes Two")]
    [TestCase("Hogwarts Legacy PS5", "Hogwarts Legacy")]
    [TestCase("Grand Theft Auto® VI", "Grand Theft Auto VI")]
    [TestCase("PS5 Remote Play", "PS5 Remote Play")]
    public void SpellsTitlesAsIgdbDoes(string title, string expected)
    {
        Assert.That(IgdbLookup.SearchName(title), Is.EqualTo(expected));
    }

    [Test]
    public void MatchesAGameByAnotherOfItsNamesWhenNoneHasThatName()
    {
        using var games = JsonDocument.Parse("""
            [{"id": 250806, "name": "Alan Wake II: Deluxe Edition", "game_type": 3, "alternative_names": [{"name": "Alan Wake 2 Deluxe Edition"}]},
             {"id": 185246, "name": "Alan Wake II", "game_type": 0, "alternative_names": [{"name": "AW2"}, {"name": "Alan Wake 2"}]}]
            """);

        Assert.That(IgdbLookup.Choose("Alan Wake 2", games.RootElement)!.Id, Is.EqualTo(185246));
        Assert.That(IgdbLookup.Choose("Alan Wake", games.RootElement), Is.Null);
    }

    [Test]
    public async Task FindsSteamGamesByTheirAppIdAndKeepsTheirOwnArtworkAndGenres()
    {
        var steam = Title(ActivityPlatform.Steam, "1174180", "Red Dead Redemption 2");
        steam.Genres = "Action|Adventure";
        steam.ArtUrl = "https://cdn.steamstatic.com/rdr2-hero.jpg";
        Seed(steam);
        _igdb.Links = """[{"id": 1837431, "game": 25076}]""";
        _igdb.Games = """
            [{"id": 25076, "name": "Red Dead Redemption 2", "game_type": 0, "first_release_date": 1540512000,
              "total_rating": 94.2, "total_rating_count": 4012, "genres": [{"name": "Shooter"}], "artworks": [{"image_id": "rdr"}]}]
            """;
        _igdb.Times = """[{"game_id": 25076, "hastily": 180000, "normally": 252000, "completely": 576000, "count": 900}]""";

        await Fill();

        var game = Find("1174180");
        Assert.That((game.IgdbId, game.ReleaseDate, game.IgdbRating, game.IgdbRatingCount), Is.EqualTo(((long?)25076, (DateOnly?)new DateOnly(2018, 10, 26), (int?)94, (int?)4012)));
        Assert.That((game.TimeToBeatMainMinutes, game.TimeToBeatExtrasMinutes, game.TimeToBeatCompletionistMinutes), Is.EqualTo(((int?)3000, (int?)4200, (int?)9600)));
        Assert.That((game.Genres, game.ArtUrl), Is.EqualTo(("Action|Adventure", "https://cdn.steamstatic.com/rdr2-hero.jpg")), "Steam's own artwork and genres stay");
        var link = _igdb.Requests.Single(request => request.Contains("/v4/external_games", StringComparison.Ordinal));
        Assert.That(link, Does.Contain("where external_game_source = 1 & uid = \"1174180\""));
        Assert.That(_igdb.Requests.Single(request => request.Contains("/v4/games", StringComparison.Ordinal)), Does.Contain("where id = 25076;"));
    }

    [Test]
    public async Task SearchesPlayStationAndXboxGamesOnTheirConsolesAndFillsOnlyMissingArtwork()
    {
        Seed(Title(ActivityPlatform.Psn, "PPSA01547_00", "Grand Theft Auto VI"), Title(ActivityPlatform.Xbox, "1", "Call of Duty®"));
        _igdb.Games = """[{"id": 52189, "name": "Grand Theft Auto VI", "game_type": 0, "artworks": [{"image_id": "gta"}], "genres": [{"name": "Shooter"}]}]""";
        _igdb.Times = "[]";

        await Fill();

        var gta = Find("PPSA01547_00");
        Assert.That((gta.IgdbId, gta.ArtUrl, gta.Genres), Is.EqualTo(((long?)52189, "https://images.igdb.com/igdb/image/upload/t_1080p/gta.jpg", "Shooter")), "PSN had no artwork or genres yet");
        Assert.That(_igdb.Requests.Count(request => request.Contains("where platforms = (48,167)", StringComparison.Ordinal)), Is.EqualTo(1));
        Assert.That(_igdb.Requests.Count(request => request.Contains("search \"Call of Duty\"", StringComparison.Ordinal) && request.Contains("where platforms = (12,49,169)", StringComparison.Ordinal)), Is.EqualTo(1));
        Assert.That(Find("1").IgdbId, Is.Null, "no game is named exactly Call of Duty");
    }

    [Test]
    public async Task LooksAgainAWeekAfterAMissAndAMonthAfterAMatch()
    {
        Seed(Title(ActivityPlatform.Nintendo, "a", "Unknown Indie Game"));
        _igdb.Games = "[]";

        await Fill();
        Assert.That(Find("a").IgdbId, Is.Null);
        var searches = _igdb.Searches;

        await Fill(Now.AddDays(6));
        Assert.That(_igdb.Searches, Is.EqualTo(searches), "not before a week");

        _igdb.Games = """[{"id": 7, "name": "Unknown Indie Game", "game_type": 0}]""";
        _igdb.Times = "[]";
        await Fill(Now.AddDays(8));
        Assert.That(Find("a").IgdbId, Is.EqualTo(7));

        await Fill(Now.AddDays(30));
        Assert.That(_igdb.Searches, Is.EqualTo(searches + 1), "a match is refreshed monthly");
    }

    [Test]
    public async Task RetriesAFailedLookupTheNextDay()
    {
        Seed(Title(ActivityPlatform.Nintendo, "a", "Some Game"));
        _igdb.Games = null;

        await Fill();
        _igdb.Games = """[{"id": 7, "name": "Some Game", "game_type": 0}]""";
        _igdb.Times = "[]";
        await Fill(Now.AddHours(23));
        Assert.That(Find("a").IgdbId, Is.Null);

        await Fill(Now.AddDays(1));
        Assert.That(Find("a").IgdbId, Is.EqualTo(7));
    }

    [Test]
    public async Task DoesNothingWithoutCredentials()
    {
        Seed(Title(ActivityPlatform.Nintendo, "a", "Some Game"));

        using var scope = _services.CreateScope();
        var lookup = new IgdbLookup(new IgdbClient(new FakePsnHttpClientFactory(_igdb), TimeProvider.System, null, " "), NullLogger<IgdbLookup>.Instance);
        await lookup.FillMissing(scope.ServiceProvider.GetRequiredService<DatabaseContext>(), Now, CancellationToken.None);

        Assert.That(_igdb.Requests, Is.Empty);
        Assert.That(Find("a").IgdbCheckedAt, Is.Null);
    }

    private IgdbLookup? _lookup;

    private async Task Fill(DateTime? now = null)
    {
        _lookup ??= new IgdbLookup(new IgdbClient(new FakePsnHttpClientFactory(_igdb), new ManualClock(new DateTimeOffset(Now)), "client-id", "secret"), NullLogger<IgdbLookup>.Instance) { RequestGap = TimeSpan.Zero };
        using var scope = _services.CreateScope();
        await _lookup.FillMissing(scope.ServiceProvider.GetRequiredService<DatabaseContext>(), now ?? Now, CancellationToken.None);
    }

    private void Seed(params GameTitleRecord[] titles)
    {
        using var scope = _services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        context.GameTitles.AddRange(titles);
        context.SaveChanges();
    }

    private GameTitleRecord Find(string titleId)
    {
        using var scope = _services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<DatabaseContext>().GameTitles.AsNoTracking().Single(title => title.TitleId == titleId);
    }

    private static GameTitleRecord Title(string platform, string titleId, string name) => new()
    {
        Platform = platform, TitleId = titleId, Title = name, FirstSeenAt = Now.AddDays(-1), LastSeenAt = Now
    };

    /// <summary>Answers Twitch's token endpoint and IGDB's games and time-to-beat queries; a null body is a 500.</summary>
    private sealed class IgdbStub : HttpMessageHandler
    {
        public string? Games { get; set; }
        public string? Times { get; set; }
        public string? Links { get; set; } = "[]";
        public List<string> Requests { get; } = new();
        public List<string> ClientIds { get; } = new();
        public int Searches => Requests.Count(request => request.Contains("/v4/games", StringComparison.Ordinal));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            var body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add($"{request.Method} {url} {body}");
            if (request.Headers.TryGetValues("Client-ID", out var ids))
                ClientIds.AddRange(ids);

            var answer = url.Contains("oauth2/token", StringComparison.Ordinal) ? """{"access_token": "token", "expires_in": 5000000}"""
                : url.EndsWith("/games", StringComparison.Ordinal) ? Games
                : url.EndsWith("/external_games", StringComparison.Ordinal) ? Links
                : Times;
            return answer == null
                ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
        }
    }
}
