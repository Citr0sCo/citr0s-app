using System.Net;
using System.Text;
using Citr0sApp.Api.Features.Activity;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
[NonParallelizable]
public sealed class XboxActivityProviderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    // Trimmed from real OpenXBL responses (December 2026); the xuid is fake.
    private const string TitleHistory = """
        {
          "content": {
            "xuid": "2535400000000001",
            "titles": [
              {
                "titleId": "1768546828",
                "pfn": null,
                "name": "ARC Raiders",
                "type": "Game",
                "devices": ["Win32"],
                "displayImage": "",
                "images": null,
                "titleHistory": { "lastTimePlayed": "2026-12-19T17:48:58.9923268Z", "visible": true, "canHide": true }
              },
              {
                "titleId": "2041941014",
                "pfn": null,
                "name": "Diablo® II: Resurrected™",
                "type": "Game",
                "devices": ["XboxOne", "XboxSeries"],
                "displayImage": "http://images-eds.xboxlive.com/image?url=abc--",
                "mediaItemType": "Application",
                "images": null,
                "titleHistory": { "lastTimePlayed": "2026-12-18T18:36:53.2005124Z", "visible": true, "canHide": false }
              },
              {
                "titleId": "2001700854",
                "name": "Call of Duty®",
                "type": "Game",
                "devices": ["PC", "XboxOne", "XboxSeries"],
                "displayImage": "http://store-images.s-microsoft.com/image/apps.1.2.3",
                "images": [
                  { "url": "https://store-images.s-microsoft.com/image/tile", "type": "Tile" },
                  { "url": "https://store-images.s-microsoft.com/image/boxart", "type": "BoxArt" }
                ],
                "titleHistory": { "lastTimePlayed": "2026-12-12T10:59:36.0014591Z", "visible": true, "canHide": false }
              },
              {
                "titleId": "1810924247",
                "name": "Minecraft for iOS",
                "type": "Game",
                "devices": ["iOS"],
                "displayImage": "https://images-eds-ssl.xboxlive.com/image?url=def--",
                "images": null,
                "titleHistory": { "lastTimePlayed": "2026-12-10T19:19:44.3793229Z", "visible": true, "canHide": false }
              },
              {
                "titleId": "327370029",
                "name": "Netflix",
                "type": "App",
                "devices": ["XboxSeries"],
                "titleHistory": { "lastTimePlayed": "2026-12-20T10:00:00Z" }
              },
              {
                "titleId": "1810111157",
                "name": "Gears of War: E-Day",
                "type": "Game",
                "devices": ["PC", "XboxSeries"],
                "displayImage": "http://store-images.s-microsoft.com/image/gears",
                "titleHistory": { "lastTimePlayed": "2026-10-31T14:22:20.2668309Z", "visible": true, "canHide": false }
              },
              {
                "titleId": "999",
                "name": "No History",
                "type": "Game",
                "devices": ["XboxSeries"],
                "titleHistory": null
              }
            ],
            "achievementSummary": { "mythicsUnlocked": 2, "totalAchievementsUnlocked": 2012 }
          },
          "code": 200
        }
        """;

    private const string Stats = """
        {
          "content": {
            "groups": [],
            "statlistscollection": [
              {
                "arrangebyfield": "xuid",
                "arrangebyfieldid": "2535400000000001",
                "stats": [
                  { "groupproperties": {}, "xuid": "2535400000000001", "scid": "00000000-0000-0000-0000-000079b58c16", "titleid": "2041941014", "name": "MinutesPlayed", "type": "Integer", "value": "70", "properties": {} },
                  { "groupproperties": {}, "xuid": "2535400000000001", "scid": "00000000-0000-0000-0000-0000774f87f6", "titleid": "2001700854", "name": "MinutesPlayed", "type": "Integer", "value": "12809", "properties": {} }
                ]
              }
            ]
          },
          "code": 200
        }
        """;

    // Trimmed from a real OpenXBL /account response; the gamertag and xuid are fake.
    private const string Account = """
        {
          "content": {
            "profileUsers": [
              {
                "id": "2535400000000001",
                "hostId": "2535400000000001",
                "settings": [
                  { "id": "Gamertag", "value": "Citr0s Test" },
                  { "id": "GameDisplayPicRaw", "value": "https://images-eds-ssl.xboxlive.com/image?url=pic" },
                  { "id": "Gamerscore", "value": "33176" },
                  { "id": "AccountTier", "value": "Gold" }
                ],
                "isSponsoredUser": false
              }
            ]
          },
          "code": 200
        }
        """;

    private string? _originalApiKey;

    [SetUp]
    public void SetUp()
    {
        _originalApiKey = Environment.GetEnvironmentVariable("ASPNETCORE_OPENXBL_API_KEY");
        Environment.SetEnvironmentVariable("ASPNETCORE_OPENXBL_API_KEY", "test-key");
    }

    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_OPENXBL_API_KEY", _originalApiKey);
    }

    [Test]
    public async Task ReturnsRecentXboxGamesWithMinutesWhereTheStatExists()
    {
        var handler = new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK);

        var entries = (await CreateProvider(handler).Poll(CancellationToken.None)).Entries;

        // ARC Raiders (Win32-only PC game), Netflix (app), Gears (older than two weeks) and the title without history are dropped.
        Assert.That(entries.Select(entry => entry.Title), Is.EqualTo(new[] { "Diablo® II: Resurrected™", "Call of Duty®", "Minecraft for iOS" }));

        var diablo = entries[0];
        Assert.That(diablo.Platform, Is.EqualTo(ActivityPlatform.Xbox));
        Assert.That(diablo.TitleId, Is.EqualTo("2041941014"));
        Assert.That(diablo.LastPlayed, Is.EqualTo(new DateTime(2026, 12, 18, 18, 36, 53, DateTimeKind.Utc).AddTicks(2005124)));
        Assert.That(diablo.LastPlayed!.Value.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(diablo.LifetimeMinutes, Is.EqualTo(70));
        Assert.That(diablo.RecentMinutes, Is.Null);
        Assert.That(diablo.StoreUrl, Is.Null);
        Assert.That(diablo.ImageUrls, Is.EqualTo(new[] { "https://images-eds-ssl.xboxlive.com/image?url=abc--" }));

        var callOfDuty = entries[1];
        Assert.That(callOfDuty.LifetimeMinutes, Is.EqualTo(12809));
        Assert.That(callOfDuty.ImageUrls, Is.EqualTo(new[]
        {
            "https://store-images.s-microsoft.com/image/apps.1.2.3",
            "https://store-images.s-microsoft.com/image/boxart",
            "https://store-images.s-microsoft.com/image/tile"
        }));

        var minecraft = entries[2];
        Assert.That(minecraft.LifetimeMinutes, Is.Null);
        Assert.That(minecraft.ImageUrls, Is.EqualTo(new[] { "https://images-eds-ssl.xboxlive.com/image?url=def--" }));

        Assert.That(handler.Requests[0].Url, Is.EqualTo("https://xbl.io/api/v2/player/titleHistory"));
        Assert.That(handler.Requests[0].ApiKey, Is.EqualTo("test-key"));
        Assert.That(handler.Requests[1].Url, Is.EqualTo("https://xbl.io/api/v2/player/stats"));
        Assert.That(handler.Requests[1].Body, Does.Contain("\"xuids\":[\"2535400000000001\"]"));
        Assert.That(handler.Requests[1].Body, Does.Contain("{\"name\":\"MinutesPlayed\",\"titleId\":\"2001700854\"}"));
        Assert.That(handler.Requests[1].Body, Does.Not.Contain("1768546828"));
        Assert.That(handler.Requests[2].Url, Is.EqualTo("https://xbl.io/api/v2/account"));
    }

    [Test]
    public async Task ReturnsTheProfileLinkAndLibraryStats()
    {
        var result = await CreateProvider(new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK)).Poll(CancellationToken.None);

        Assert.That(result.Profile!.Name, Is.EqualTo("Citr0s Test"));
        Assert.That(result.Profile.Url, Is.EqualTo("https://www.xbox.com/en-US/play/user/Citr0s%20Test"));

        // Played: Diablo II, Call of Duty, Minecraft and Gears (older than two weeks). Not counted: ARC Raiders
        // (Win32-only), Netflix (app) and the title without a last-played time.
        Assert.That(result.Library!.PlayedCount, Is.EqualTo(4));
        Assert.That(result.Library.RecentlyActiveCount, Is.EqualTo(3));
        Assert.That(result.Library.AchievementsUnlocked, Is.EqualTo(2012));
        Assert.That(result.Library.Gamerscore, Is.EqualTo(33176));
        Assert.That(result.Library.TotalPlaytimeMinutes, Is.Null);
        Assert.That(result.Library.Trophies, Is.Null);
    }

    [Test]
    public async Task TreatsAnXboxLiveThrottleReplyAsAMissingAccount()
    {
        var handler = new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK)
        {
            AccountBody = """{"content":{"version":1,"currentRequests":11,"maxRequests":10,"periodInSeconds":15,"limitType":"Rate"},"code":200}"""
        };

        var result = await CreateProvider(handler).Poll(CancellationToken.None);

        Assert.That(result.Profile, Is.Null);
        Assert.That(result.Library!.Gamerscore, Is.Null);
        Assert.That(result.Entries, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task StillReturnsGamesWhenTheAccountCannotBeRead()
    {
        var handler = new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK) { AccountStatus = HttpStatusCode.ServiceUnavailable };

        var result = await CreateProvider(handler).Poll(CancellationToken.None);

        Assert.That(result.Entries, Has.Count.EqualTo(3));
        Assert.That(result.Profile, Is.Null);
        Assert.That(result.Library!.Gamerscore, Is.Null);
        Assert.That(result.Library.PlayedCount, Is.EqualTo(4));
    }

    [Test]
    public async Task ReadsResponsesWithoutTheContentWrapper()
    {
        const string history = """{"xuid":"1","titles":[{"titleId":"5","name":"Halo","type":"Game","devices":["XboxSeries"],"titleHistory":{"lastTimePlayed":"2026-12-19T10:00:00Z"}}]}""";
        const string stats = """{"statlistscollection":[{"stats":[{"titleid":"5","name":"MinutesPlayed","value":"42"}]}]}""";

        var entries = (await CreateProvider(new StubHandler(history, HttpStatusCode.OK, stats, HttpStatusCode.OK)).Poll(CancellationToken.None)).Entries;

        Assert.That(entries.Single().LifetimeMinutes, Is.EqualTo(42));
    }

    [TestCase("http://images-eds.xboxlive.com/image?url=x", "https://images-eds-ssl.xboxlive.com/image?url=x")]
    [TestCase("http://store-images.s-microsoft.com/image/apps.1", "https://store-images.s-microsoft.com/image/apps.1")]
    [TestCase("https://images-eds-ssl.xboxlive.com/image?url=y", "https://images-eds-ssl.xboxlive.com/image?url=y")]
    public void RewritesCoverUrlsToHttps(string url, string expected)
    {
        Assert.That(XboxActivityProvider.ToHttps(url), Is.EqualTo(expected));
    }

    [Test]
    public async Task KeepsEntriesWithoutMinutesWhenTheStatsCallFails()
    {
        var handler = new StubHandler(TitleHistory, HttpStatusCode.OK, "rate limited", HttpStatusCode.TooManyRequests);

        var entries = (await CreateProvider(handler).Poll(CancellationToken.None)).Entries;

        Assert.That(entries, Has.Count.EqualTo(3));
        Assert.That(entries.All(entry => entry.LifetimeMinutes == null), Is.True);
    }

    [Test]
    public void ThrowsWhenTheKeyIsRejected()
    {
        var handler = new StubHandler("""{"code":"ERROR","message":"API key required."}""", HttpStatusCode.Unauthorized, Stats, HttpStatusCode.OK);

        Assert.ThrowsAsync<HttpRequestException>(() => CreateProvider(handler).Poll(CancellationToken.None));
    }

    [Test]
    public void ThrowsWhenNoTitlesListIsReturned()
    {
        var handler = new StubHandler("""{"content":{"xuid":"1"},"code":200}""", HttpStatusCode.OK, Stats, HttpStatusCode.OK);

        Assert.ThrowsAsync<InvalidOperationException>(() => CreateProvider(handler).Poll(CancellationToken.None));
    }

    [Test]
    public async Task SkipsTheStatsCallWhenNothingWasPlayedRecently()
    {
        var handler = new StubHandler("""{"xuid":"1","titles":[]}""", HttpStatusCode.OK, Stats, HttpStatusCode.OK);

        var entries = (await CreateProvider(handler).Poll(CancellationToken.None)).Entries;

        Assert.That(entries, Is.Empty);
        Assert.That(handler.Requests.Select(request => request.Url), Does.Not.Contain("https://xbl.io/api/v2/player/stats"));
    }

    [Test]
    public void IsNotConfiguredWithoutAnApiKey()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_OPENXBL_API_KEY", null);

        Assert.That(CreateProvider(new StubHandler("", HttpStatusCode.OK, "", HttpStatusCode.OK)).IsConfigured, Is.False);
    }

    private static XboxActivityProvider CreateProvider(StubHandler handler)
    {
        return new XboxActivityProvider(new StubHttpClientFactory(new HttpClient(handler)), NullLogger<XboxActivityProvider>.Instance, new FixedTimeProvider(Now));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class StubHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class StubHandler(string historyBody, HttpStatusCode historyStatus, string statsBody, HttpStatusCode statsStatus) : HttpMessageHandler
    {
        public List<(string Url, string? ApiKey, string? Body)> Requests { get; } = new();

        public HttpStatusCode AccountStatus { get; init; } = HttpStatusCode.OK;

        public string? AccountBody { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            var apiKey = request.Headers.TryGetValues("X-Authorization", out var values) ? values.Single() : null;
            var body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((url, apiKey, body));

            if (url.EndsWith("/account", StringComparison.Ordinal))
                return new HttpResponseMessage(AccountStatus) { Content = new StringContent(AccountBody ?? Account, Encoding.UTF8, "application/json") };

            var isStats = url.EndsWith("/player/stats", StringComparison.Ordinal);
            return new HttpResponseMessage(isStats ? statsStatus : historyStatus)
            {
                Content = new StringContent(isStats ? statsBody : historyBody, Encoding.UTF8, "application/json")
            };
        }
    }
}
