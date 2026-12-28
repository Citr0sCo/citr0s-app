using System.Net;
using System.Text;
using Citr0sApp.Api.Features.Activity;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
[NonParallelizable]
public sealed class SteamActivityProviderTests
{
    private string? _originalApiKey;
    private string? _originalSteamId;

    private const string TestSteamId = "76561198000000001";

    [SetUp]
    public void SetUp()
    {
        _originalApiKey = Environment.GetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY");
        _originalSteamId = Environment.GetEnvironmentVariable("ASPNETCORE_STEAM_ID");
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY", "test-key");
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_ID", TestSteamId);
    }

    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY", _originalApiKey);
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_ID", _originalSteamId);
    }

    [Test]
    public async Task ReadsUnlockedAchievementsWithGlobalRarity()
    {
        var handler = new RouteHandler
        {
            ["GetPlayerAchievements"] = (HttpStatusCode.OK, """
                {"playerstats":{"steamID":"76561198044950293","gameName":"Dirt Town","achievements":[
                  {"apiname":"ACH_WIN","achieved":1,"unlocktime":1766100000,"name":"Winner","description":"Win a race"},
                  {"apiname":"ACH_LOSE","achieved":0,"unlocktime":0,"name":"Loser","description":""}
                ],"success":true}}
                """),
            ["GetGlobalAchievementPercentagesForApp"] = (HttpStatusCode.OK, """
                {"achievementpercentages":{"achievements":[{"name":"ACH_WIN","percent":"12.5"},{"name":"ACH_LOSE","percent":80}]}}
                """)
        };
        var provider = new SteamActivityProvider(new FakePsnHttpClientFactory(handler));

        var set = await provider.GetAchievements(new AchievementTitle { TitleId = "20", TitleName = "Dirt Town" }, CancellationToken.None);
        var unlocks = set.Unlocks;

        // Two achievements, one unlocked; the average player unlocks (12.5 + 80) / 2 = 46.25% of the set.
        Assert.That((set.Total, set.Unlocked, set.AverageCompletion), Is.EqualTo(((int?)2, 1, (double?)46.25)));

        var unlock = unlocks.Single();
        Assert.That(unlock.AchievementId, Is.EqualTo("ACH_WIN"));
        Assert.That(unlock.Name, Is.EqualTo("Winner"));
        Assert.That(unlock.UnlockedAt, Is.EqualTo(DateTimeOffset.FromUnixTimeSeconds(1766100000).UtcDateTime));
        Assert.That(unlock.RarityPercent, Is.EqualTo(12.5));
        Assert.That(handler.Urls[0], Does.Contain("appid=20&l=english"));
        Assert.That(handler.Urls[1], Does.Contain("gameid=20"));
    }

    [Test]
    public async Task TreatsGamesWithoutStatsAsHavingNoUnlocks()
    {
        var handler = new RouteHandler { ["GetPlayerAchievements"] = (HttpStatusCode.BadRequest, """{"playerstats":{"error":"Requested app has no stats","success":false}}""") };

        var unlocks = (await new SteamActivityProvider(new FakePsnHttpClientFactory(handler)).GetAchievements(new AchievementTitle { TitleId = "30" }, CancellationToken.None)).Unlocks;

        Assert.That(unlocks, Is.Empty);
        Assert.That(handler.Urls, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task ListsPlayedGamesForTheAchievementSyncWithPlaytimeAsTheMarker()
    {
        const string body = """
            {"response":{"games":[
              {"appid":20,"name":"Dirt Town","playtime_2weeks":90,"playtime_forever":120,"img_icon_url":"","rtime_last_played":1766100000},
              {"appid":40,"name":"Never Played","playtime_forever":0,"img_icon_url":"","rtime_last_played":0}
            ]}}
            """;
        var provider = new SteamActivityProvider(new StubHttpClientFactory(new HttpClient(new StubHandler(HttpStatusCode.OK, body))));

        var titles = (await provider.Poll(CancellationToken.None)).AchievementTitles;

        Assert.That(titles.Select(title => (title.TitleId, title.Marker)), Is.EqualTo(new[] { ("20", "120") }));
    }

    [Test]
    public async Task ListsEveryGamePlayedSinceLastYearWithStoreHeaderArt()
    {
        // 1 Jan 2025 00:00 UTC is 1735689600: the history for a poll in December 2026 starts there.
        const string body = """
            {"response":{"games":[
              {"appid":20,"name":"Dirt Town","playtime_forever":120,"img_icon_url":"","rtime_last_played":1766100000},
              {"appid":30,"name":"Last year","playtime_forever":50,"img_icon_url":"","rtime_last_played":1735689600},
              {"appid":40,"name":"Before that","playtime_forever":50,"img_icon_url":"","rtime_last_played":1735689599},
              {"appid":50,"name":"Never Played","playtime_forever":0,"img_icon_url":"","rtime_last_played":0}
            ]}}
            """;
        var provider = new SteamActivityProvider(new StubHttpClientFactory(new HttpClient(new StubHandler(HttpStatusCode.OK, body))),
            new FixedTimeProvider(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero)));

        var titles = (await provider.Poll(CancellationToken.None)).Titles;

        Assert.That(titles.Select(title => title.TitleId), Is.EquivalentTo(new[] { "20", "30" }));
        Assert.That(titles.Single(title => title.TitleId == "20").ArtUrl,
            Is.EqualTo("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/20/header.jpg"));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Test]
    public async Task ReturnsEveryRecentlyPlayedGameButOnlyTheNewestTenInTheFeed()
    {
        var games = string.Join(",", Enumerable.Range(1, 12).Select(id =>
            "{\"appid\":" + id + ",\"name\":\"Game " + id + "\",\"playtime_2weeks\":10,\"playtime_forever\":100,\"img_icon_url\":\"\",\"rtime_last_played\":" + (1766000000 + id) + "}"));
        var provider = new SteamActivityProvider(new StubHttpClientFactory(new HttpClient(new StubHandler(HttpStatusCode.OK, "{\"response\":{\"games\":[" + games + "]}}"))));

        var result = await provider.Poll(CancellationToken.None);

        Assert.That(result.Entries, Has.Count.EqualTo(10));
        Assert.That(result.Entries[0].TitleId, Is.EqualTo("12"));
        Assert.That(result.Played, Has.Count.EqualTo(12));
    }

    [Test]
    public async Task ReturnsRecentlyPlayedGamesNewestFirstWithImageFallbacks()
    {
        const string body = """
            {"response":{"game_count":3,"games":[
              {"appid":10,"name":"Older","playtime_2weeks":30,"playtime_forever":600,"img_icon_url":"abc","rtime_last_played":1766000000},
              {"appid":20,"name":"Dirt Town","playtime_2weeks":90,"playtime_forever":120,"img_icon_url":"","rtime_last_played":1766100000},
              {"appid":30,"name":"Not recent","playtime_2weeks":0,"playtime_forever":50,"img_icon_url":"def","rtime_last_played":1765000000}
            ]}}
            """;
        var handler = new StubHandler(HttpStatusCode.OK, body);
        var provider = new SteamActivityProvider(new StubHttpClientFactory(new HttpClient(handler)));

        var result = await provider.Poll(CancellationToken.None);
        var entries = result.Entries;

        Assert.That(provider.IsConfigured, Is.True);
        Assert.That(handler.RequestedUrl, Does.Contain($"steamid={TestSteamId}"));
        // "Not recent" has no playtime in the last two weeks: in the feed, but not in the playtime history.
        Assert.That(entries.Select(entry => entry.Title), Is.EqualTo(new[] { "Dirt Town", "Older", "Not recent" }));
        Assert.That(result.Played.Select(entry => entry.Title), Is.EqualTo(new[] { "Dirt Town", "Older" }));
        Assert.That(result.KnownTotals, Has.Count.GreaterThan(result.Played.Count), "every game's total, however long ago it was played");
        Assert.That(entries[2].RecentMinutes, Is.EqualTo(0));

        var dirtTown = entries[0];
        Assert.That(dirtTown.Platform, Is.EqualTo(ActivityPlatform.Steam));
        Assert.That(dirtTown.TitleId, Is.EqualTo("20"));
        Assert.That(dirtTown.RecentMinutes, Is.EqualTo(90));
        Assert.That(dirtTown.LifetimeMinutes, Is.EqualTo(120));
        Assert.That(dirtTown.RecentIsPartial, Is.False);
        Assert.That(dirtTown.LastPlayed, Is.EqualTo(DateTimeOffset.FromUnixTimeSeconds(1766100000).UtcDateTime));
        Assert.That(dirtTown.StoreUrl, Is.EqualTo("https://store.steampowered.com/app/20"));
        Assert.That(dirtTown.ImageUrls, Is.EqualTo(new[]
        {
            "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/20/header.jpg",
            "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/20/capsule_184x69.jpg"
        }));

        Assert.That(entries[1].ImageUrls[0], Is.EqualTo("https://media.steampowered.com/steamcommunity/public/images/apps/10/abc.jpg"));
        Assert.That(entries[1].ImageUrls, Has.Count.EqualTo(3));
    }

    [Test]
    public void ThrowsWhenSteamReturnsAnErrorStatus()
    {
        var provider = new SteamActivityProvider(new StubHttpClientFactory(new HttpClient(new StubHandler(HttpStatusCode.InternalServerError, "oops"))));

        Assert.ThrowsAsync<HttpRequestException>(() => provider.Poll(CancellationToken.None));
    }

    [Test]
    public void ThrowsWhenSteamReturnsNoGamesList()
    {
        var provider = new SteamActivityProvider(new StubHttpClientFactory(new HttpClient(new StubHandler(HttpStatusCode.OK, """{"response":{}}"""))));

        Assert.ThrowsAsync<InvalidOperationException>(() => provider.Poll(CancellationToken.None));
    }

    [Test]
    public void IsNotConfiguredWithoutAnApiKey()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY", null);

        var provider = new SteamActivityProvider(new StubHttpClientFactory(new HttpClient()));

        Assert.That(provider.IsConfigured, Is.False);
    }

    [Test]
    public void IsNotConfiguredWithoutASteamId()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_ID", " ");

        var provider = new SteamActivityProvider(new StubHttpClientFactory(new HttpClient()));

        Assert.That(provider.IsConfigured, Is.False);
    }

    /// <summary>Answers by the first route key the URL contains.</summary>
    private sealed class RouteHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, (HttpStatusCode Status, string Body)> _routes = new();

        public List<string> Urls { get; } = new();

        public (HttpStatusCode Status, string Body) this[string key]
        {
            set => _routes[key] = value;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            Urls.Add(url);
            var route = _routes.FirstOrDefault(pair => url.Contains(pair.Key, StringComparison.Ordinal));
            return Task.FromResult(route.Key == null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(route.Value.Status) { Content = new StringContent(route.Value.Body, Encoding.UTF8, "application/json") });
        }
    }

    private sealed class StubHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string? RequestedUrl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUrl = request.RequestUri?.ToString();
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
