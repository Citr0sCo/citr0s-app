using System.Net;
using Citr0sApp.Api.Features.Activity;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
[NonParallelizable]
public sealed class PsnActivityProviderTests
{
    // Trimmed from a real game list response (December 2026).
    private const string Titles = """
        {
          "titles": [
            {
              "titleId": "PPSA01547_00",
              "name": "Grand Theft Auto VI",
              "localizedName": "Grand Theft Auto VI",
              "imageUrl": "https://image.api.playstation.com/vulcan/ap/rnd/202606/1818/gta.png",
              "localizedImageUrl": "https://image.api.playstation.com/vulcan/ap/rnd/202606/1818/gta.png",
              "category": "ps5_native_game",
              "service": "none(purchased)",
              "playCount": 56,
              "concept": {
                "id": 10000730, "titleIds": ["PPSA01547_00"], "name": "Grand Theft Auto VI", "genres": ["ACTION", "ADVENTURE"],
                "media": { "images": [
                  { "url": "https://image.api.playstation.com/vulcan/ap/rnd/gta-banner.jpg", "format": "UNKNOWN", "type": "FOUR_BY_THREE_BANNER" },
                  { "url": "https://image.api.playstation.com/vulcan/ap/rnd/gta-hero.jpg", "format": "UNKNOWN", "type": "GAMEHUB_COVER_ART" }
                ] }
              },
              "firstPlayedDateTime": "2026-11-19T00:00:10.110000Z",
              "lastPlayedDateTime": "2026-12-18T17:40:45.120000Z",
              "playDuration": "PT142H30M33S"
            },
            {
              "titleId": "PPSA04998_00",
              "name": "ARC Raiders",
              "localizedName": "ARC Raiders",
              "imageUrl": "https://image.api.playstation.com/vulcan/ap/rnd/arc.png",
              "localizedImageUrl": "https://image.api.playstation.com/vulcan/ap/rnd/arc-gb.png",
              "category": "ps5_native_game",
              "concept": null,
              "lastPlayedDateTime": "2026-12-15T14:08:29.070000Z",
              "playDuration": "PT16H4M51S"
            },
            {
              "titleId": "PPSA25286_00",
              "name": "Crimson Desert Enhanced",
              "localizedName": "Crimson Desert Enhanced",
              "imageUrl": "https://image.api.playstation.com/vulcan/ap/rnd/crimson.png",
              "category": "ps5_native_game",
              "lastPlayedDateTime": "2026-11-05T10:58:00.830000Z",
              "playDuration": "PT63H39M52S"
            }
          ],
          "previousOffset": 0,
          "totalItemCount": 3
        }
        """;

    private string _npssoFile = null!;
    private string? _originalFile;
    private FakePsn _psn = null!;
    private ManualClock _clock = null!;

    [SetUp]
    public void SetUp()
    {
        _npssoFile = Path.Combine(Path.GetTempPath(), $"psn-npsso-{Guid.NewGuid():N}.txt");
        File.WriteAllText(_npssoFile, "npsso-one");
        _originalFile = Environment.GetEnvironmentVariable("ASPNETCORE_PSN_NPSSO_FILE");
        Environment.SetEnvironmentVariable("ASPNETCORE_PSN_NPSSO_FILE", _npssoFile);
        _psn = new FakePsn { Titles = () => FakePsn.Json(HttpStatusCode.OK, Titles) };
        _clock = new ManualClock(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
    }

    [TearDown]
    public void TearDown()
    {
        File.Delete(_npssoFile);
        Environment.SetEnvironmentVariable("ASPNETCORE_PSN_NPSSO_FILE", _originalFile);
    }

    [Test]
    public async Task ReturnsTheNewestGamesWithLifetimeMinutes()
    {
        var result = await CreateProvider().Poll(CancellationToken.None);
        var entries = result.Entries;

        // Crimson Desert is older than two weeks: in the feed, but not in the playtime history.
        Assert.That(entries.Select(entry => entry.Title), Is.EqualTo(new[] { "Grand Theft Auto VI", "ARC Raiders", "Crimson Desert Enhanced" }));
        Assert.That(result.Played.Select(entry => entry.Title), Is.EqualTo(new[] { "Grand Theft Auto VI", "ARC Raiders" }));
        Assert.That(result.KnownTotals, Has.Count.GreaterThan(result.Played.Count), "every game's total, however long ago it was played");

        var gta = entries[0];
        Assert.That(gta.Platform, Is.EqualTo(ActivityPlatform.Psn));
        Assert.That(gta.TitleId, Is.EqualTo("PPSA01547_00"));
        Assert.That(gta.LastPlayed, Is.EqualTo(new DateTime(2026, 12, 18, 17, 40, 45, 120, DateTimeKind.Utc)));
        Assert.That(gta.LastPlayed!.Value.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(gta.LifetimeMinutes, Is.EqualTo(142 * 60 + 30));
        Assert.That(gta.RecentMinutes, Is.Null);
        Assert.That(gta.StoreUrl, Is.EqualTo("https://store.playstation.com/concept/10000730"));
        Assert.That(gta.ImageUrls, Is.EqualTo(new[] { "https://image.api.playstation.com/vulcan/ap/rnd/202606/1818/gta.png" }));

        Assert.That(gta.Genres, Is.EqualTo(new[] { "ACTION", "ADVENTURE" }));

        var arc = entries[1];
        Assert.That(arc.StoreUrl, Is.Null);
        Assert.That(arc.Genres, Is.Null);
        Assert.That(arc.ImageUrls, Is.EqualTo(new[]
        {
            "https://image.api.playstation.com/vulcan/ap/rnd/arc-gb.png",
            "https://image.api.playstation.com/vulcan/ap/rnd/arc.png"
        }));

        var titlesRequest = _psn.Requests.Single(request => request.Url.Contains("/gamelist/"));
        Assert.That(titlesRequest.Url, Does.Contain("categories=ps4_game,ps5_native_game"));
        Assert.That(titlesRequest.Authorization, Is.EqualTo("Bearer access-1"));
    }

    [Test]
    public async Task SignsInAgainOnceWhenTheAccessTokenIsRejected()
    {
        var calls = 0;
        _psn.Titles = () => ++calls == 1
            ? FakePsn.Json(HttpStatusCode.Unauthorized, "{}")
            : FakePsn.Json(HttpStatusCode.OK, Titles);

        var entries = (await CreateProvider().Poll(CancellationToken.None)).Entries;

        Assert.That(entries, Has.Count.EqualTo(3));
        Assert.That(calls, Is.EqualTo(2));
        Assert.That(_psn.TokenGrantTypes, Is.EqualTo(new[] { "grant_type=authorization_code", "grant_type=refresh_token" }));
    }

    [Test]
    public void ThrowsWhenAccessIsStillRejectedAfterSigningInAgain()
    {
        _psn.Titles = () => FakePsn.Json(HttpStatusCode.Unauthorized, "{}");

        Assert.ThrowsAsync<HttpRequestException>(() => CreateProvider().Poll(CancellationToken.None));
    }

    [Test]
    public void ThrowsWhenTheNpssoIsRejected()
    {
        _psn.Authorize = () => FakePsn.Redirect("com.scee.psxandroid.scecompcall://redirect/?error=login_required");

        Assert.ThrowsAsync<PsnAuthException>(() => CreateProvider().Poll(CancellationToken.None));
    }

    [Test]
    public async Task ReturnsLibraryStatsTrophiesAndTheProfileLink()
    {
        var result = await CreateProvider().Poll(CancellationToken.None);

        Assert.That(result.Library!.PlayedCount, Is.EqualTo(3));
        Assert.That(result.Library.RecentlyActiveCount, Is.EqualTo(2));
        Assert.That(result.Library.TotalPlaytimeMinutes, Is.EqualTo((142 * 60 + 30) + (16 * 60 + 4) + (63 * 60 + 39)));
        Assert.That(result.Library.TrophyLevel, Is.EqualTo(294));
        Assert.That(result.Library.Trophies!.Platinum, Is.EqualTo(10));
        Assert.That(result.Library.Trophies.Gold, Is.EqualTo(98));
        Assert.That(result.Library.Trophies.Silver, Is.EqualTo(439));
        Assert.That(result.Library.Trophies.Bronze, Is.EqualTo(2157));
        Assert.That(result.Library.Gamerscore, Is.Null);

        Assert.That(result.Profile!.Name, Is.EqualTo("Citr0s_Test"));
        Assert.That(result.Profile.Url, Is.EqualTo("https://profile.playstation.com/Citr0s_Test"));
    }

    [Test]
    public async Task LooksUpTheProfileOnlyOnce()
    {
        var provider = CreateProvider();

        await provider.Poll(CancellationToken.None);
        var second = await provider.Poll(CancellationToken.None);

        Assert.That(second.Profile!.Name, Is.EqualTo("Citr0s_Test"));
        Assert.That(_psn.Requests.Count(request => request.Url.EndsWith("/profiles", StringComparison.Ordinal)), Is.EqualTo(1));
    }

    [Test]
    public async Task ReturnsTheAvatarAndPresenceWithTheLaterOfLastOnlineAndLastPlayed()
    {
        _psn.Profile = () => FakePsn.Json(HttpStatusCode.OK, """
            {"onlineId":"Citr0s_Test","avatars":[{"size":"s","url":"http://psn-rsc.prod.dl.playstation.net/avatar-s.png"},
             {"size":"xl","url":"http://psn-rsc.prod.dl.playstation.net/avatar-xl.png"},{"size":"m","url":"http://psn-rsc.prod.dl.playstation.net/avatar-m.png"}]}
            """);

        var profile = (await CreateProvider().Poll(CancellationToken.None)).Profile!;

        Assert.That(profile.AvatarUrl, Is.EqualTo("https://psn-rsc.prod.dl.playstation.net/avatar-xl.png"));
        Assert.That(profile.Status, Is.EqualTo(PresenceStatus.Offline));
        Assert.That(profile.CurrentGame, Is.Null);
        Assert.That(profile.LastOnline, Is.EqualTo(new DateTime(2026, 12, 19, 22, 10, 0, DateTimeKind.Utc)));
    }

    [Test]
    public async Task ReadsTheCurrentGameFromThePresence()
    {
        _psn.Presence = () => FakePsn.Json(HttpStatusCode.OK, """
            {"basicPresence":{"availability":"availableToPlay","primaryPlatformInfo":{"onlineStatus":"online","platform":"PS5","lastOnlineDate":"2026-12-20T11:55:00Z"},
             "gameTitleInfoList":[{"npTitleId":"PPSA01547_00","titleName":"Grand Theft Auto VI","format":"PS5","launchPlatform":"PS5"}]}}
            """);

        var profile = (await CreateProvider().Poll(CancellationToken.None)).Profile!;

        Assert.That(profile.Status, Is.EqualTo(PresenceStatus.Online));
        Assert.That(profile.CurrentGame, Is.EqualTo("Grand Theft Auto VI"));
    }

    [Test]
    public async Task UsesTheLastPlayedGameWhenPresenceIsOlderOrMissing()
    {
        _psn.Presence = () => FakePsn.Json(HttpStatusCode.OK, """{"basicPresence":{"availability":"availableToPlay","primaryPlatformInfo":{"onlineStatus":"standby","lastOnlineDate":"2026-01-01T00:00:00Z"}}}""");
        var profile = (await CreateProvider().Poll(CancellationToken.None)).Profile!;
        Assert.That(profile.Status, Is.EqualTo(PresenceStatus.Away));
        Assert.That(profile.LastOnline, Is.EqualTo(new DateTime(2026, 12, 18, 17, 40, 45, 120, DateTimeKind.Utc)));

        _psn.Presence = () => new HttpResponseMessage(HttpStatusCode.Forbidden);
        profile = (await CreateProvider().Poll(CancellationToken.None)).Profile!;
        Assert.That(profile.Status, Is.Null);
        Assert.That(profile.LastOnline, Is.EqualTo(new DateTime(2026, 12, 18, 17, 40, 45, 120, DateTimeKind.Utc)));
    }

    [Test]
    public async Task ListsEveryTitlePlayedSinceLastYearWithArtwork()
    {
        var result = await CreateProvider().Poll(CancellationToken.None);

        Assert.That(result.Titles.Select(title => title.Title), Is.EqualTo(new[] { "Grand Theft Auto VI", "ARC Raiders", "Crimson Desert Enhanced" }));
        Assert.That(result.Titles[0].ArtUrl, Is.EqualTo("https://image.api.playstation.com/vulcan/ap/rnd/gta-hero.jpg"));
        Assert.That(result.Titles[1].ArtUrl, Is.Null);
    }

    [Test]
    public async Task PagesThroughTheWholeGameList()
    {
        _psn.Titles = () => _psn.Requests.Last().Url.Contains("offset=0")
            ? FakePsn.Json(HttpStatusCode.OK, """
                {"titles":[{"titleId":"A","name":"A","lastPlayedDateTime":"2026-12-19T10:00:00Z","playDuration":"PT2H"}],
                 "nextOffset":200,"previousOffset":0,"totalItemCount":201}
                """)
            : FakePsn.Json(HttpStatusCode.OK, """
                {"titles":[{"titleId":"B","name":"B","lastPlayedDateTime":"2025-01-01T10:00:00Z","playDuration":"PT1H"}],
                 "previousOffset":0,"totalItemCount":201}
                """);

        var result = await CreateProvider().Poll(CancellationToken.None);

        var pages = _psn.Requests.Where(request => request.Url.Contains("/gamelist/")).Select(request => request.Url).ToList();
        Assert.That(pages, Has.Count.EqualTo(2));
        Assert.That(pages[0], Does.Contain("limit=200&offset=0"));
        Assert.That(pages[1], Does.Contain("limit=200&offset=200"));
        Assert.That(result.Library!.PlayedCount, Is.EqualTo(2));
        Assert.That(result.Library.TotalPlaytimeMinutes, Is.EqualTo(180));
        Assert.That(result.Entries.Select(entry => entry.TitleId), Is.EqualTo(new[] { "A", "B" }));
        Assert.That(result.Played.Select(entry => entry.TitleId), Is.EqualTo(new[] { "A" }));
    }

    [Test]
    public async Task StillReturnsGamesWhenTrophiesCannotBeRead()
    {
        _psn.TrophySummary = () => FakePsn.Json(HttpStatusCode.ServiceUnavailable, "{}");

        var result = await CreateProvider().Poll(CancellationToken.None);

        Assert.That(result.Entries, Has.Count.EqualTo(3));
        Assert.That(result.Library!.Trophies, Is.Null);
        Assert.That(result.Profile, Is.Null);
    }

    [Test]
    public async Task ListsTrophySetsWithEarnedTrophies()
    {
        // Shapes from a real trophyTitles response (December 2026).
        _psn.TrophyTitles = () => FakePsn.Json(HttpStatusCode.OK, """
            {"trophyTitles":[
              {"npServiceName":"trophy2","npCommunicationId":"NPWR21085_00","trophySetVersion":"01.00","trophyTitleName":"Grand Theft Auto VI","trophyTitlePlatform":"PS5",
               "hasTrophyGroups":false,"definedTrophies":{"bronze":40,"silver":10,"gold":5,"platinum":1},"progress":45,
               "earnedTrophies":{"bronze":26,"silver":0,"gold":1,"platinum":0},"hiddenFlag":false,"lastUpdatedDateTime":"2026-12-18T16:57:39Z"},
              {"npServiceName":"trophy","npCommunicationId":"NPWR10000_00","trophyTitleName":"Never Played","trophyTitlePlatform":"PS4",
               "earnedTrophies":{"bronze":0,"silver":0,"gold":0,"platinum":0},"lastUpdatedDateTime":"2017-01-01T10:00:00Z"}
            ],"totalItemCount":2}
            """);

        var titles = (await CreateProvider().Poll(CancellationToken.None)).AchievementTitles;

        var gta = titles.Single();
        Assert.That(gta.TitleId, Is.EqualTo("NPWR21085_00"));
        Assert.That(gta.TitleName, Is.EqualTo("Grand Theft Auto VI"));
        Assert.That(gta.ServiceName, Is.EqualTo("trophy2"));
        Assert.That(gta.LastActivityAt, Is.EqualTo(new DateTime(2026, 12, 18, 16, 57, 39, DateTimeKind.Utc)));
        Assert.That(gta.Marker, Does.EndWith("/0,1,0,26"));
    }

    [Test]
    public async Task StillPollsGamesWhenTrophyTitlesCannotBeRead()
    {
        _psn.TrophyTitles = () => FakePsn.Json(HttpStatusCode.InternalServerError, "{}");

        var result = await CreateProvider().Poll(CancellationToken.None);

        Assert.That(result.Entries, Has.Count.EqualTo(3));
        Assert.That(result.AchievementTitles, Is.Empty);
    }

    [Test]
    public async Task ReadsEarnedTrophiesWithNamesAndRarity()
    {
        _psn.EarnedTrophies = () => FakePsn.Json(HttpStatusCode.OK, """
            {"trophySetVersion":"01.00","hasTrophyGroups":false,"lastUpdatedDateTime":"2026-12-18T16:57:39Z","totalItemCount":3,"trophies":[
              {"trophyId":0,"trophyHidden":false,"earned":false,"trophyType":"platinum","trophyRare":0,"trophyEarnedRate":"0.1"},
              {"trophyId":1,"trophyHidden":false,"earned":true,"earnedDateTime":"2026-11-19T00:50:26Z","trophyType":"bronze","trophyRare":3,"trophyEarnedRate":"62.4"},
              {"trophyId":2,"trophyHidden":false,"earned":true,"earnedDateTime":"2026-12-02T21:05:00Z","trophyType":"gold","trophyRare":1,"trophyEarnedRate":"4.8"}
            ]}
            """);
        _psn.TrophyNames = () => FakePsn.Json(HttpStatusCode.OK, """
            {"trophySetVersion":"01.00","hasTrophyGroups":false,"totalItemCount":3,"trophies":[
              {"trophyId":0,"trophyHidden":false,"trophyType":"platinum","trophyName":"Legend","trophyDetail":"All trophies","trophyIconUrl":"https://psnobj.example/0.png","trophyGroupId":"default"},
              {"trophyId":1,"trophyHidden":false,"trophyType":"bronze","trophyName":"Welcome","trophyDetail":"Start","trophyIconUrl":"https://psnobj.example/1.png","trophyGroupId":"default"},
              {"trophyId":2,"trophyHidden":false,"trophyType":"gold","trophyName":"Heist","trophyDetail":"Finish","trophyIconUrl":"https://psnobj.example/2.png","trophyGroupId":"default"}
            ]}
            """);
        var title = new AchievementTitle { TitleId = "NPWR21085_00", TitleName = "Grand Theft Auto VI", ServiceName = "trophy2" };

        var set = await CreateProvider().GetAchievements(title, CancellationToken.None);
        var unlocks = set.Unlocks;

        Assert.That((set.Total, set.Unlocked), Is.EqualTo(((int?)3, 2)));
        Assert.That(set.AverageCompletion, Is.EqualTo((0.1 + 62.4 + 4.8) / 3).Within(1e-9));

        Assert.That(unlocks.Select(unlock => (unlock.AchievementId, unlock.Name, unlock.TrophyType, unlock.RarityPercent)),
            Is.EqualTo(new[] { ("1", (string?)"Welcome", (string?)"bronze", (double?)62.4), ("2", "Heist", "gold", 4.8) }));
        Assert.That(unlocks[1].UnlockedAt, Is.EqualTo(new DateTime(2026, 12, 2, 21, 5, 0, DateTimeKind.Utc)));
        Assert.That(unlocks[1].IconUrl, Is.EqualTo("https://psnobj.example/2.png"));
        Assert.That(_psn.Requests.Select(request => request.Url), Has.Some.EndsWith("/trophy/v1/users/me/npCommunicationIds/NPWR21085_00/trophyGroups/all/trophies?npServiceName=trophy2"));
        Assert.That(_psn.Requests.Select(request => request.Url), Has.Some.EndsWith("/trophy/v1/npCommunicationIds/NPWR21085_00/trophyGroups/all/trophies?npServiceName=trophy2"));
    }

    [TestCase("PT142H30M33S", 8550)]
    [TestCase("PT6M6S", 6)]
    [TestCase("PT45S", 0)]
    [TestCase("P1DT2H", 1560)]
    [TestCase("", null)]
    [TestCase("not a duration", null)]
    public void ParsesIsoDurationsIntoMinutes(string duration, int? expected)
    {
        Assert.That(PsnActivityProvider.ParseDurationMinutes(duration), Is.EqualTo(expected));
    }

    private PsnActivityProvider CreateProvider()
    {
        var factory = new FakePsnHttpClientFactory(_psn);
        return new PsnActivityProvider(factory, new PsnAuthClient(factory, NullLogger<PsnAuthClient>.Instance, _clock), NullLogger<PsnActivityProvider>.Instance, _clock);
    }
}
