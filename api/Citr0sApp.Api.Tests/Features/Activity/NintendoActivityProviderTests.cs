using System.Net;
using System.Text;
using System.Text.Json;
using Citr0sApp.Api.Data;
using Citr0sApp.Api.Features.Activity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
[NonParallelizable]
public sealed class NintendoActivityProviderTests
{
    private static readonly string[] EnvironmentNames = { "ASPNETCORE_NINTENDO_SESSION_TOKEN", "ASPNETCORE_NINTENDO_SESSION_TOKEN_FILE", "ASPNETCORE_NINTENDO_PLAYER" };

    private readonly Dictionary<string, string?> _originalEnvironment = new();
    private SqliteConnection _connection = null!;
    private ServiceProvider _services = null!;
    private ManualTime _time = null!;
    private NintendoHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        foreach (var name in EnvironmentNames)
            _originalEnvironment[name] = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable("ASPNETCORE_NINTENDO_SESSION_TOKEN", "test-session-token");
        Environment.SetEnvironmentVariable("ASPNETCORE_NINTENDO_SESSION_TOKEN_FILE", null);
        Environment.SetEnvironmentVariable("ASPNETCORE_NINTENDO_PLAYER", null);

        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _services = new ServiceCollection()
            .AddDbContext<DatabaseContext>(options => options.UseSqlite(_connection))
            .BuildServiceProvider();
        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<DatabaseContext>().Database.EnsureCreated();

        _time = new ManualTime(new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero));
        _handler = new NintendoHandler();
    }

    [TearDown]
    public void TearDown()
    {
        _services.Dispose();
        _connection.Dispose();
        foreach (var (name, value) in _originalEnvironment)
            Environment.SetEnvironmentVariable(name, value);
    }

    [Test]
    public void ParseReadsEachDaysPlayersAndGames()
    {
        using var document = JsonDocument.Parse(Summaries(Day("2026-12-21", Player("p1", "Citr0s", Game("0400486024DEC000", "Ocarina of Time", 5)))));

        var day = NintendoDailySummaries.Parse(document.RootElement).Single();

        Assert.That(day.Date, Is.EqualTo(new DateOnly(2026, 12, 21)));
        var player = day.Players.Single();
        Assert.That((player.PlayerId, player.Nickname, player.ImageUrl), Is.EqualTo(("p1", "Citr0s", "https://storage.example/p1.jpg")));
        var game = player.Games.Single();
        Assert.That((game.TitleId, game.Title, game.Minutes), Is.EqualTo(("0400486024DEC000", "Ocarina of Time", 5)));
        Assert.That(game.ImageUrl, Does.EndWith("_512"));
        Assert.That(game.StoreUrl, Does.StartWith("https://ec.nintendo.com/apps/"));
    }

    [Test]
    public void ChoosePlayerTakesTheConfiguredPlayerOtherwiseWhoeverPlayedMost()
    {
        using var document = JsonDocument.Parse(Summaries(Day("2026-12-21",
            Player("p1", "Citr0s", Game("A", "Zelda", 5)),
            Player("p2", "Guest", Game("B", "Kart", 40)))));
        var days = NintendoDailySummaries.Parse(document.RootElement);

        Assert.That(NintendoDailySummaries.ChoosePlayer(days, "citr0s")?.PlayerId, Is.EqualTo("p1"));
        Assert.That(NintendoDailySummaries.ChoosePlayer(days, "p1")?.PlayerId, Is.EqualTo("p1"));
        Assert.That(NintendoDailySummaries.ChoosePlayer(days, null)?.PlayerId, Is.EqualTo("p2"));
        Assert.That(NintendoDailySummaries.ChoosePlayer(days, "Nobody"), Is.Null);

        var mine = NintendoDailySummaries.GamesPerDay(days, "p1");
        var everyone = NintendoDailySummaries.GamesPerDay(days, null);
        Assert.That(mine.Select(play => play.Game.Title), Is.EqualTo(new[] { "Zelda" }));
        Assert.That(everyone.Sum(play => play.Game.Minutes), Is.EqualTo(45));
    }

    [Test]
    public async Task PollBuildsTheFeedProfileAndATotalThatOnlyGrows()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_NINTENDO_PLAYER", "Citr0s");
        var provider = CreateProvider();
        _handler.Daily = Summaries(Day("2026-12-21", Player("p1", "Citr0s", Game("A", "Zelda", 5)), Player("p2", "Guest", Game("B", "Kart", 40))));

        var first = await provider.Poll(CancellationToken.None);

        var entry = first.Entries.Single();
        Assert.That((entry.Platform, entry.TitleId, entry.Title, entry.RecentMinutes, entry.LifetimeMinutes), Is.EqualTo((ActivityPlatform.Nintendo, "A", "Zelda", (int?)5, (int?)5)));
        Assert.That(entry.LifetimeIsTracked, Is.True, "Nintendo has no lifetime figure, only what the dashboard recorded");
        Assert.That(entry.LastPlayed, Is.EqualTo(_time.GetUtcNow().UtcDateTime), "today's minutes were first seen by this poll");
        Assert.That(first.Played.Single().LifetimeMinutes, Is.EqualTo(5), "the tracked total feeds the playtime history");
        Assert.That(first.Profile!.Name, Is.EqualTo("Citr0s"));
        Assert.That(first.Profile.Status, Is.EqualTo(PresenceStatus.Online));
        Assert.That(first.Profile.CurrentGame, Is.EqualTo("Zelda"));
        Assert.That(first.Profile.LastOnline, Is.EqualTo(entry.LastPlayed));
        Assert.That(_handler.Authorizations, Has.All.EqualTo("Bearer test-id-token"));

        // Later the same day Nintendo reports more minutes, then (while still counting) briefly fewer.
        _time.Advance(TimeSpan.FromMinutes(30));
        _handler.Daily = Summaries(Day("2026-12-21", Player("p1", "Citr0s", Game("A", "Zelda", 35))));
        var second = await provider.Poll(CancellationToken.None);
        Assert.That(second.Played.Single().LifetimeMinutes, Is.EqualTo(35));
        Assert.That(second.Entries.Single().LastPlayed, Is.EqualTo(_time.GetUtcNow().UtcDateTime));
        Assert.That(second.Profile!.Status, Is.EqualTo(PresenceStatus.Online));
        Assert.That(second.Profile.CurrentGame, Is.EqualTo("Zelda"));

        var increasedAt = _time.GetUtcNow().UtcDateTime;
        _time.Advance(TimeSpan.FromMinutes(15));
        _handler.Daily = Summaries(Day("2026-12-21", Player("p1", "Citr0s", Game("A", "Zelda", 30))));
        var third = await provider.Poll(CancellationToken.None);
        Assert.That(third.Played.Single().LifetimeMinutes, Is.EqualTo(35));
        Assert.That(third.Entries.Single().LastPlayed, Is.EqualTo(increasedAt));
        Assert.That(third.Profile!.Status, Is.Null, "no more minutes than the previous poll means no longer flagged online");
        Assert.That(third.Profile.CurrentGame, Is.Null);
    }

    [Test]
    public async Task DoesNotReportAPastDayCorrectionAsOnline()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_NINTENDO_PLAYER", "Citr0s");
        var provider = CreateProvider();
        _handler.Daily = Summaries(Day("2026-12-20", Player("p1", "Citr0s", Game("A", "Zelda", 30))));

        var first = await provider.Poll(CancellationToken.None);

        Assert.That(first.Profile!.Status, Is.Null);
        Assert.That(first.Profile.CurrentGame, Is.Null);

        _handler.Daily = Summaries(Day("2026-12-20", Player("p1", "Citr0s", Game("A", "Zelda", 45))));
        var second = await provider.Poll(CancellationToken.None);

        Assert.That(second.Profile!.Status, Is.Null, "yesterday's minutes are not playing now");
        Assert.That(second.Profile.CurrentGame, Is.Null);
    }

    [Test]
    public async Task DaysOutsideTheLastTwoWeeksCountTowardsTheTotalButNotRecentMinutes()
    {
        var provider = CreateProvider();
        _handler.Daily = Summaries(
            Day("2026-12-21", Player("p1", "Citr0s", Game("A", "Zelda", 10))),
            Day("2026-12-01", Player("p1", "Citr0s", Game("A", "Zelda", 60), Game("C", "Metroid", 20))));

        var result = await provider.Poll(CancellationToken.None);

        Assert.That(result.Entries.Select(entry => entry.Title), Is.EqualTo(new[] { "Zelda", "Metroid" }));
        var zelda = result.Entries[0];
        var metroid = result.Entries[1];
        Assert.That(zelda.RecentMinutes, Is.EqualTo(10));
        Assert.That(metroid.RecentMinutes, Is.EqualTo(0), "set, so it is never derived from snapshots");
        Assert.That((zelda.LifetimeMinutes, metroid.LifetimeMinutes), Is.EqualTo(((int?)70, (int?)20)));
        Assert.That(metroid.LastPlayed, Is.EqualTo(new DateTime(2026, 12, 1, 23, 59, 59, DateTimeKind.Utc)), "a past day first seen later is placed at its end");
        Assert.That(result.Played.Select(entry => (entry.Title, entry.LifetimeMinutes)), Is.EqualTo(new[] { ("Zelda", (int?)70) }));
        Assert.That(result.Titles, Has.Count.EqualTo(2));

        var library = result.Library!;
        Assert.That((library.PlayedCount, library.RecentlyActiveCount, library.TotalPlaytimeMinutes, library.DaysPlayed), Is.EqualTo((2, 1, (int?)90, (int?)2)));
        Assert.That(library.TrackedSince, Is.EqualTo(new DateOnly(2026, 12, 1)));
        Assert.That(library.Gamerscore, Is.Null);
    }

    [Test]
    public async Task NoLibraryIsReportedBeforeAnythingIsPlayed()
    {
        var result = await CreateProvider().Poll(CancellationToken.None);

        Assert.That(result.Library, Is.Null);
        Assert.That(result.Entries, Is.Empty);
    }

    [Test]
    public void PollFailsWhenNoConsoleIsLinked()
    {
        _handler.DevicesStatus = HttpStatusCode.NotFound;

        Assert.ThrowsAsync<HttpRequestException>(() => CreateProvider().Poll(CancellationToken.None));
    }

    [Test]
    public void IsConfiguredOnlyWithASessionToken()
    {
        Assert.That(CreateProvider().IsConfigured, Is.True);

        Environment.SetEnvironmentVariable("ASPNETCORE_NINTENDO_SESSION_TOKEN", null);
        Environment.SetEnvironmentVariable("ASPNETCORE_NINTENDO_SESSION_TOKEN_FILE", Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid()}.txt"));
        Assert.That(CreateProvider().IsConfigured, Is.False);
    }

    private NintendoActivityProvider CreateProvider()
    {
        var factory = new StubHttpClientFactory(_handler);
        return new NintendoActivityProvider(
            factory,
            new NintendoAuthClient(factory, _time),
            _services.GetRequiredService<IServiceScopeFactory>(),
            _time,
            NullLogger<NintendoActivityProvider>.Instance);
    }

    private static string Summaries(params string[] days) => $"{{\"dailySummaries\":[{string.Join(",", days)}],\"lastUpdatedAt\":1797837983}}";

    private static string Day(string date, params string[] players) =>
        $"{{\"date\":\"{date}\",\"result\":\"CALCULATING\",\"playingTime\":0,\"timeZoneUtcOffsetSeconds\":0,\"players\":[{string.Join(",", players)}]}}";

    private static string Player(string id, string nickname, params string[] games) =>
        $"{{\"profile\":{{\"playerId\":\"{id}\",\"nickname\":\"{nickname}\",\"imageUri\":\"https://storage.example/{id}.jpg\"}},\"playingTime\":0,\"playedGames\":[{string.Join(",", games)}]}}";

    private static string Game(string id, string title, int minutes) =>
        $"{{\"meta\":{{\"applicationId\":\"{id}\",\"title\":\"{title}\",\"imageUri\":{{\"small\":\"https://atum-img-lp1.cdn.nintendo.net/i/c/{id}_128\",\"large\":\"https://atum-img-lp1.cdn.nintendo.net/i/c/{id}_512\"}},\"shopUri\":\"https://ec.nintendo.com/apps/{id}/GB\"}},\"playingTime\":{minutes}}}";

    private sealed class NintendoHandler : HttpMessageHandler
    {
        public string Daily { get; set; } = Summaries();
        public HttpStatusCode DevicesStatus { get; set; } = HttpStatusCode.OK;
        public List<string?> Authorizations { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/connect/1.0.0/api/token")
                return Reply(HttpStatusCode.OK, "{\"id_token\":\"test-id-token\",\"access_token\":\"unused\",\"expires_in\":900}");

            Authorizations.Add(request.Headers.Authorization?.ToString());
            return path switch
            {
                "/v3/actions/user/fetchOwnedDevices" => DevicesStatus == HttpStatusCode.OK
                    ? Reply(HttpStatusCode.OK, "{\"ownedDevices\":[{\"deviceId\":\"device-1\",\"label\":\"Switch 2\"}]}")
                    : Reply(DevicesStatus, "{\"errorCode\":\"resource_is_not_found\"}"),
                "/v2/actions/playSummary/fetchDailySummaries" => Reply(HttpStatusCode.OK, Daily),
                _ => Reply(HttpStatusCode.NotFound, "")
            };
        }

        private static Task<HttpResponseMessage> Reply(HttpStatusCode status, string body) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
