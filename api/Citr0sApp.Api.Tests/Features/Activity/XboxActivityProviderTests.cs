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
                "achievement": { "currentAchievements": 12, "totalAchievements": 40, "currentGamerscore": 300, "totalGamerscore": 1000 },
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
                "achievement": { "currentAchievements": 0, "totalAchievements": 50, "currentGamerscore": 0, "totalGamerscore": 1000 },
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

    // Trimmed from a real OpenXBL /achievements/player/{xuid}/{titleId} response.
    private const string Achievements = """
        {
          "content": {
            "achievements": [
              {
                "id": "25", "name": "The First Step", "progressState": "Achieved",
                "progression": { "requirements": [], "timeUnlocked": "2026-07-29T15:33:58.8830000Z" },
                "mediaAssets": [{ "name": "icon", "type": "Icon", "url": "https://images-eds-ssl.xboxlive.com/image?url=ach25" }],
                "rarity": { "currentCategory": "Common", "currentPercentage": 11.08 },
                "rewards": [{ "name": null, "value": "100", "type": "Gamerscore", "valueType": "Int" }]
              },
              {
                "id": "26", "name": "Locked", "progressState": "NotStarted",
                "progression": { "requirements": [], "timeUnlocked": "0001-01-01T00:00:00.0000000Z" },
                "rarity": { "currentCategory": "Rare", "currentPercentage": 2.5 },
                "rewards": [{ "value": "50", "type": "Gamerscore" }]
              }
            ],
            "pagingInfo": { "continuationToken": null, "totalRecords": 2 }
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

        var result = await CreateProvider(handler).Poll(CancellationToken.None);
        var entries = result.Entries;

        // ARC Raiders (Win32-only PC game), Netflix (app) and the title without history are dropped. Gears is
        // older than two weeks: still in the feed, but not in the playtime history.
        Assert.That(entries.Select(entry => entry.Title), Is.EqualTo(new[] { "Diablo® II: Resurrected™", "Call of Duty®", "Minecraft for iOS", "Gears of War: E-Day" }));
        Assert.That(result.Played.Select(entry => entry.Title), Is.EqualTo(new[] { "Diablo® II: Resurrected™", "Call of Duty®", "Minecraft for iOS" }));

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
        Assert.That(result.Profile.AvatarUrl, Is.EqualTo("https://images-eds-ssl.xboxlive.com/image?url=pic"));
        Assert.That(result.Profile.Status, Is.EqualTo(PresenceStatus.Offline));
        Assert.That(result.Profile.CurrentGame, Is.Null);
        // Presence (19 Dec 21:00) is later than the last game (18 Dec), and is read as UTC.
        Assert.That(result.Profile.LastOnline, Is.EqualTo(new DateTime(2026, 12, 19, 21, 0, 0, DateTimeKind.Utc).AddTicks(1234567)));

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
    public async Task ReadsTheCurrentGameFromThePresence()
    {
        var handler = new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK)
        {
            PresenceBody = """
                {"content":[{"xuid":"2535400000000001","state":"Online","devices":[{"type":"D","titles":[
                  {"id":"750323071","name":"Home","activity":{}},
                  {"id":"2001700854","name":"Call of Duty®","activity":{"richPresence":"In lobby"}}
                ]}],"lastSeen":{"deviceType":"Scarlett","titleId":"750323071","titleName":"Home","timestamp":"2026-12-19T21:00:00.1234567"}}],"code":200}
                """
        };

        var profile = (await CreateProvider(handler).Poll(CancellationToken.None)).Profile!;

        Assert.That(profile.Status, Is.EqualTo(PresenceStatus.Online));
        Assert.That(profile.CurrentGame, Is.EqualTo("Call of Duty®"));
    }

    [Test]
    public async Task UsesTheLastPlayedGameWhenPresenceIsStaleOrThrottled()
    {
        var stale = new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK)
        {
            PresenceBody = """{"content":[{"xuid":"1","state":"Online","lastSeen":{"timestamp":"2024-12-05T15:23:17.0688891"}}],"code":200}"""
        };
        var profile = (await CreateProvider(stale).Poll(CancellationToken.None)).Profile!;
        Assert.That(profile.Status, Is.EqualTo(PresenceStatus.Online));
        // Diablo II (18 Dec) is the latest game; apps such as Netflix do not count.
        Assert.That(profile.LastOnline, Is.EqualTo(new DateTime(2026, 12, 18, 18, 36, 53, DateTimeKind.Utc).AddTicks(2005124)));

        var throttled = new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK)
        {
            PresenceBody = """{"content":{"version":1,"currentRequests":11,"maxRequests":10,"periodInSeconds":15,"limitType":"Rate"},"code":200}"""
        };
        profile = (await CreateProvider(throttled).Poll(CancellationToken.None)).Profile!;
        Assert.That(profile.Status, Is.Null);
        Assert.That(profile.Name, Is.EqualTo("Citr0s Test"));
    }

    [Test]
    public async Task ListsEveryTitlePlayedSinceLastYear()
    {
        var titles = (await CreateProvider(new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK)).Poll(CancellationToken.None)).Titles;

        Assert.That(titles.Select(title => title.Title), Is.EqualTo(new[] { "Diablo® II: Resurrected™", "Call of Duty®", "Minecraft for iOS", "Gears of War: E-Day" }));
        Assert.That(titles.All(title => title.ArtUrl == null), Is.True);
    }

    [Test]
    public async Task ListsTitlesWithUnlocksForTheAchievementSync()
    {
        var titles = (await CreateProvider(new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK)).Poll(CancellationToken.None)).AchievementTitles;

        // Call of Duty has no unlocks; titles without achievement data are skipped too.
        Assert.That(titles.Select(title => (title.TitleId, title.Marker)), Is.EqualTo(new[] { ("2041941014", "12/300") }));
        Assert.That(titles[0].LastActivityAt, Is.EqualTo(new DateTime(2026, 12, 18, 18, 36, 53, 200, DateTimeKind.Utc).AddTicks(5124)));
    }

    [Test]
    public async Task ReadsUnlockedAchievementsWithRarityAndGamerscore()
    {
        var handler = new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK) { AchievementsBody = Achievements };
        var provider = CreateProvider(handler);
        var title = (await provider.Poll(CancellationToken.None)).AchievementTitles.Single();

        var set = await provider.GetAchievements(title, CancellationToken.None);
        var unlocks = set.Unlocks;

        Assert.That((set.Total, set.Unlocked), Is.EqualTo(((int?)2, 1)));
        Assert.That(set.AverageCompletion, Is.EqualTo((11.08 + 2.5) / 2).Within(1e-9));

        Assert.That(handler.Requests.Last().Url, Is.EqualTo("https://xbl.io/api/v2/achievements/player/2535400000000001/2041941014"));
        var unlock = unlocks.Single();
        Assert.That(unlock.AchievementId, Is.EqualTo("25"));
        Assert.That(unlock.Name, Is.EqualTo("The First Step"));
        Assert.That(unlock.UnlockedAt, Is.EqualTo(new DateTime(2026, 7, 29, 15, 33, 58, 883, DateTimeKind.Utc)));
        Assert.That(unlock.RarityPercent, Is.EqualTo(11.08));
        Assert.That(unlock.Gamerscore, Is.EqualTo(100));
        Assert.That(unlock.IconUrl, Is.EqualTo("https://images-eds-ssl.xboxlive.com/image?url=ach25"));
    }

    [Test]
    public async Task FailsTheUnlockReadWhenXboxLiveThrottles()
    {
        var handler = new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK)
        {
            AchievementsBody = """{"content":{"version":1,"currentRequests":31,"maxRequests":30,"periodInSeconds":300,"limitType":"Rate"},"code":200}"""
        };
        var provider = CreateProvider(handler);
        var title = (await provider.Poll(CancellationToken.None)).AchievementTitles.Single();

        Assert.ThrowsAsync<HttpRequestException>(() => provider.GetAchievements(title, CancellationToken.None));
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
        Assert.That(result.Entries, Has.Count.EqualTo(4));
    }

    [Test]
    public async Task StillReturnsGamesWhenTheAccountCannotBeRead()
    {
        var handler = new StubHandler(TitleHistory, HttpStatusCode.OK, Stats, HttpStatusCode.OK) { AccountStatus = HttpStatusCode.ServiceUnavailable };

        var result = await CreateProvider(handler).Poll(CancellationToken.None);

        Assert.That(result.Entries, Has.Count.EqualTo(4));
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

        Assert.That(entries, Has.Count.EqualTo(4));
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
    public async Task ReadsTheRestOfTheLibrarysTotalsOncePerStart()
    {
        var handler = new StubHandler(LargeHistory(), HttpStatusCode.OK, LargeStats(), HttpStatusCode.OK);
        var provider = CreateProvider(handler);

        var first = await provider.Poll(CancellationToken.None);
        await provider.Poll(CancellationToken.None);

        Assert.That(first.KnownTotals.Select(title => title.LifetimeMinutes), Is.EqualTo(Enumerable.Range(1, 12).Select(id => (int?)(id * 10))));
        Assert.That(StatsRequests(handler), Is.EqualTo(3), "the feed on each poll, the other titles once");
    }

    [Test]
    public async Task AsksForTheLibrarysTotalsAgainAfterXboxLiveThrottles()
    {
        var handler = new StubHandler(LargeHistory(), HttpStatusCode.OK, "{\"content\":{\"limitType\":\"Rate\",\"maxRequests\":\"30\"},\"code\":200}", HttpStatusCode.OK);
        var provider = CreateProvider(handler);

        var first = await provider.Poll(CancellationToken.None);
        await provider.Poll(CancellationToken.None);

        Assert.That(first.KnownTotals, Is.Empty);
        Assert.That(StatsRequests(handler), Is.EqualTo(4));
    }

    private static int StatsRequests(StubHandler handler) => handler.Requests.Count(request => request.Url.EndsWith("/player/stats", StringComparison.Ordinal));

    /// <summary>Twelve old games: ten fill the feed, two are left over.</summary>
    private static string LargeHistory() => "{\"xuid\":\"1\",\"titles\":[" + string.Join(",", Enumerable.Range(1, 12).Select(id =>
        $"{{\"titleId\":\"{id}\",\"name\":\"Game {id}\",\"type\":\"Game\",\"devices\":[\"XboxOne\"],\"titleHistory\":{{\"lastTimePlayed\":\"2024-01-{id:00}T10:00:00Z\"}}}}")) + "]}";

    private static string LargeStats() => "{\"statlistscollection\":[{\"stats\":[" + string.Join(",", Enumerable.Range(1, 12).Select(id =>
        $"{{\"name\":\"MinutesPlayed\",\"titleid\":\"{id}\",\"value\":\"{id * 10}\"}}")) + "]}]}";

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
        // A fresh client per call: the provider disposes each one.
        return new XboxActivityProvider(new FakePsnHttpClientFactory(handler), NullLogger<XboxActivityProvider>.Instance, new FixedTimeProvider(Now));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class StubHandler(string historyBody, HttpStatusCode historyStatus, string statsBody, HttpStatusCode statsStatus) : HttpMessageHandler
    {
        public List<(string Url, string? ApiKey, string? Body)> Requests { get; } = new();

        public HttpStatusCode AccountStatus { get; init; } = HttpStatusCode.OK;

        public string? AccountBody { get; init; }

        public string? AchievementsBody { get; init; }

        // Shape from a real OpenXBL /presence response (December 2026).
        public string PresenceBody { get; init; } = """
            {"content":[{"xuid":"2535400000000001","state":"Offline","lastSeen":{"deviceType":"Scarlett","titleId":"750323071","titleName":"Home","timestamp":"2026-12-19T21:00:00.1234567"}}],"code":200}
            """;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            var apiKey = request.Headers.TryGetValues("X-Authorization", out var values) ? values.Single() : null;
            var body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((url, apiKey, body));

            if (url.Contains("/achievements/player/", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(AchievementsBody ?? "{}", Encoding.UTF8, "application/json") };

            if (url.EndsWith("/presence", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(PresenceBody, Encoding.UTF8, "application/json") };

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
