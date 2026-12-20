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

    [SetUp]
    public void SetUp()
    {
        _originalApiKey = Environment.GetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY");
        _originalSteamId = Environment.GetEnvironmentVariable("ASPNETCORE_STEAM_ID");
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY", "test-key");
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_ID", null);
    }

    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY", _originalApiKey);
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_ID", _originalSteamId);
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

        var entries = (await provider.Poll(CancellationToken.None)).Entries;

        Assert.That(provider.IsConfigured, Is.True);
        Assert.That(handler.RequestedUrl, Does.Contain($"steamid={SteamActivityProvider.DefaultSteamId}"));
        Assert.That(entries.Select(entry => entry.Title), Is.EqualTo(new[] { "Dirt Town", "Older" }));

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
