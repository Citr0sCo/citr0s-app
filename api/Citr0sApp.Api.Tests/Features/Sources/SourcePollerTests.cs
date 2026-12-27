using System.Net;
using Citr0sApp.Api.Data;
using Citr0sApp.Api.Features.Sources;
using Citr0sApp.Api.Features.SteamApi;
using Citr0sApp.Api.Features.SteamApi.Types;
using Citr0sApp.Api.Features.UptimeKuma;
using Citr0sApp.Api.Features.UptimeKuma.Types;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Sources;

[TestFixture]
[NonParallelizable]
public sealed class SourcePollerTests
{
    private static readonly string[] EnvironmentNames =
    {
        "ASPNETCORE_STEAM_API_KEY", "ASPNETCORE_STEAM_ID", "ASPNETCORE_UPTIME_KUMA_BASE_URL", "ASPNETCORE_UPTIME_KUMA_URL", "ASPNETCORE_UPTIME_KUMA_API_KEY"
    };

    private const string TestSteamId = "76561198000000001";

    private readonly Dictionary<string, string?> _originalEnvironment = new();
    private SqliteConnection _connection = null!;
    private ServiceProvider _services = null!;
    private SourceHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        foreach (var name in EnvironmentNames)
            _originalEnvironment[name] = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_API_KEY", "test-key");
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_ID", TestSteamId);
        Environment.SetEnvironmentVariable("ASPNETCORE_UPTIME_KUMA_BASE_URL", "https://uptime.test");
        Environment.SetEnvironmentVariable("ASPNETCORE_UPTIME_KUMA_API_KEY", null);

        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _services = new ServiceCollection()
            .AddDbContext<DatabaseContext>(options => options.UseSqlite(_connection))
            .BuildServiceProvider();
        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<DatabaseContext>().Database.EnsureCreated();

        _handler = new SourceHandler();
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
    public async Task PollOnceSavesEverySourceForTheControllersToServe()
    {
        var snapshots = new SourceSnapshots(_services.GetRequiredService<IServiceScopeFactory>());
        await CreatePoller(snapshots).PollOnce(CancellationToken.None);

        var steam = new SteamApiController(snapshots);
        var profile = Value(await steam.GetUserProfile(CancellationToken.None));
        Assert.That(profile.Username, Is.EqualTo("Citr0s"));
        Assert.That(profile.Status, Is.EqualTo(SteamUserStatus.Online));
        Assert.That(Value(await steam.GetUserProfileDecoration(CancellationToken.None)).AvatarBorder, Does.EndWith("/frame.png"));
        var stats = Value(await steam.GetOwnedGameStats(CancellationToken.None));
        Assert.That((stats.TotalOwned, stats.Played, stats.RecentlyActive), Is.EqualTo((2, 1, 1)));

        var status = await new UptimeKumaController(snapshots).GetStatus(CancellationToken.None);
        Assert.That(status.Monitors.Select(monitor => monitor.Name), Is.EqualTo(new[] { "Test server" }));
    }

    [Test]
    public async Task ServingAPageNeverCallsOutAndARestartServesTheSavedCopy()
    {
        await CreatePoller(new SourceSnapshots(_services.GetRequiredService<IServiceScopeFactory>())).PollOnce(CancellationToken.None);
        var requestsAfterPoll = _handler.Requests.Count;

        // A new store, as after a restart: nothing in memory, so it reads the database.
        var restarted = new SourceSnapshots(_services.GetRequiredService<IServiceScopeFactory>());
        var profile = Value(await new SteamApiController(restarted).GetUserProfile(CancellationToken.None));
        var status = await new UptimeKumaController(restarted).GetStatus(CancellationToken.None);

        Assert.That(profile.Username, Is.EqualTo("Citr0s"));
        Assert.That(status.Monitors, Has.Count.EqualTo(1));
        Assert.That(_handler.Requests, Has.Count.EqualTo(requestsAfterPoll));
    }

    [Test]
    public async Task AFailedReadKeepsTheLastGoodCopy()
    {
        var snapshots = new SourceSnapshots(_services.GetRequiredService<IServiceScopeFactory>());
        var poller = CreatePoller(snapshots);
        await poller.PollOnce(CancellationToken.None);

        _handler.Players = "[]";
        _handler.UptimeKumaFails = true;
        await poller.PollOnce(CancellationToken.None);

        var profile = Value(await new SteamApiController(snapshots).GetUserProfile(CancellationToken.None));
        var status = await new UptimeKumaController(snapshots).GetStatus(CancellationToken.None);
        Assert.That(profile.HasError, Is.False);
        Assert.That(profile.Username, Is.EqualTo("Citr0s"));
        Assert.That(status.Monitors, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task NothingIsServedBeforeTheFirstPollAndOnlyTheConfiguredAccountIsRead()
    {
        var snapshots = new SourceSnapshots(_services.GetRequiredService<IServiceScopeFactory>());
        var steam = new SteamApiController(snapshots);

        Assert.That((await steam.GetUserProfile(CancellationToken.None)).Result, Is.InstanceOf<NotFoundObjectResult>());
        Assert.That((await new UptimeKumaController(snapshots).GetStatus(CancellationToken.None)).Monitors, Is.Empty);

        await CreatePoller(snapshots).PollOnce(CancellationToken.None);

        Assert.That(_handler.Requests.Where(uri => uri.Contains("steamid")), Has.All.Contains(TestSteamId));
    }

    [Test]
    public async Task ChangingTheSteamIdServesTheNewAccountOnlyOnceItHasBeenRead()
    {
        var snapshots = new SourceSnapshots(_services.GetRequiredService<IServiceScopeFactory>());
        await CreatePoller(snapshots).PollOnce(CancellationToken.None);

        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_ID", "76561198000000002");

        Assert.That((await new SteamApiController(snapshots).GetUserProfile(CancellationToken.None)).Result, Is.InstanceOf<NotFoundObjectResult>());
    }

    [Test]
    public async Task SteamIsNotReadWithoutASteamId()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_STEAM_ID", null);
        var snapshots = new SourceSnapshots(_services.GetRequiredService<IServiceScopeFactory>());

        await CreatePoller(snapshots).PollOnce(CancellationToken.None);

        Assert.That(_handler.Requests.Where(uri => uri.Contains("steampowered")), Is.Empty);
        Assert.That((await new SteamApiController(snapshots).GetUserProfile(CancellationToken.None)).Result, Is.InstanceOf<NotFoundObjectResult>());
    }

    private SourcePoller CreatePoller(SourceSnapshots snapshots)
    {
        var factory = new StubHttpClientFactory(_handler);
        return new SourcePoller(
            snapshots,
            new SteamApiService(factory),
            new UptimeKumaService(factory, NullLogger<UptimeKumaService>.Instance),
            TimeProvider.System,
            NullLogger<SourcePoller>.Instance);
    }

    private static T Value<T>(ActionResult<T> result) where T : class =>
        (T)((ObjectResult)result.Result!).Value!;

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class SourceHandler : HttpMessageHandler
    {
        public List<string> Requests { get; } = new();
        public string Players { get; set; } = "[{\"personaname\":\"Citr0s\",\"avatarfull\":\"https://avatars.test/a.jpg\",\"profileurl\":\"https://steamcommunity.com/id/citr0s\",\"personastate\":1,\"lastlogoff\":1766000000}]";
        public bool UptimeKumaFails { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            lock (Requests)
                Requests.Add(uri.ToString());

            if (uri.Host == "uptime.test" && UptimeKumaFails)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));

            var content = uri.AbsolutePath switch
            {
                "/ISteamUser/GetPlayerSummaries/v0002/" => $"{{\"response\":{{\"players\":{Players}}}}}",
                "/IPlayerService/GetProfileItemsEquipped/v1/" => "{\"response\":{\"avatar_frame\":{\"image_small\":\"frame.png\"},\"mini_profile_background\":{\"movie_mp4\":\"background.mp4\"}}}",
                "/IPlayerService/GetOwnedGames/v0001/" => "{\"response\":{\"game_count\":2,\"games\":[{\"appid\":1,\"playtime_forever\":90,\"playtime_2weeks\":30},{\"appid\":2,\"playtime_forever\":0}]}}",
                "/api/status-page/default" => "{\"publicGroupList\":[{\"name\":\"Game Servers\",\"monitorList\":[{\"id\":1,\"name\":\"Test server\"}]}]}",
                "/api/status-page/heartbeat/default" => "{\"heartbeatList\":{\"1\":[{\"status\":1,\"time\":\"2026-12-20 12:00:00.000\",\"msg\":\"OK\",\"ping\":20}]},\"uptimeList\":{\"1_24\":1}}",
                _ => string.Empty
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content) });
        }
    }
}
