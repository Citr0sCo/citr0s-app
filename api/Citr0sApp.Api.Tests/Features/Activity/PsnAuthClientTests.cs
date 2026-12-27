using System.Net;
using Citr0sApp.Api.Features.Activity;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

[TestFixture]
[NonParallelizable]
public sealed class PsnAuthClientTests
{
    private string _npssoFile = null!;
    private string? _originalFile;
    private string? _originalNpsso;
    private FakePsn _psn = null!;
    private ManualClock _clock = null!;

    [SetUp]
    public void SetUp()
    {
        _npssoFile = Path.Combine(Path.GetTempPath(), $"psn-npsso-{Guid.NewGuid():N}.txt");
        File.WriteAllText(_npssoFile, "npsso-one\n");
        _originalFile = Environment.GetEnvironmentVariable("ASPNETCORE_PSN_NPSSO_FILE");
        _originalNpsso = Environment.GetEnvironmentVariable("ASPNETCORE_PSN_NPSSO");
        Environment.SetEnvironmentVariable("ASPNETCORE_PSN_NPSSO_FILE", _npssoFile);
        Environment.SetEnvironmentVariable("ASPNETCORE_PSN_NPSSO", null);
        _psn = new FakePsn();
        _clock = new ManualClock(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
    }

    [TearDown]
    public void TearDown()
    {
        File.Delete(_npssoFile);
        Environment.SetEnvironmentVariable("ASPNETCORE_PSN_NPSSO_FILE", _originalFile);
        Environment.SetEnvironmentVariable("ASPNETCORE_PSN_NPSSO", _originalNpsso);
    }

    [Test]
    public async Task SignsInFromTheNpssoFileAndCachesTheAccessToken()
    {
        var auth = CreateClient();

        Assert.That(await auth.GetAccessToken(CancellationToken.None), Is.EqualTo("access-1"));
        Assert.That(await auth.GetAccessToken(CancellationToken.None), Is.EqualTo("access-1"));

        Assert.That(_psn.Requests, Has.Count.EqualTo(2));
        Assert.That(_psn.Requests[0].Cookie, Is.EqualTo("npsso=npsso-one"));
        Assert.That(_psn.Requests[1].Body, Does.Contain("code=v3.code"));
        Assert.That(_psn.Requests[1].Authorization, Does.StartWith("Basic "));
    }

    [Test]
    public async Task RefreshesWhileTheRefreshTokenIsValid()
    {
        var auth = CreateClient();
        await auth.GetAccessToken(CancellationToken.None);

        _clock.Advance(TimeSpan.FromHours(2));
        await auth.GetAccessToken(CancellationToken.None);

        Assert.That(_psn.TokenGrantTypes, Is.EqualTo(new[] { "grant_type=authorization_code", "grant_type=refresh_token" }));
        Assert.That(_psn.Requests.Last().Body, Does.Contain("refresh_token=refresh-1"));
    }

    [Test]
    public async Task SignsInAgainFromTheNpssoOnceTheTenDayRefreshTokenRunsOut()
    {
        var auth = CreateClient();
        await auth.GetAccessToken(CancellationToken.None);

        _clock.Advance(TimeSpan.FromDays(10));
        await auth.GetAccessToken(CancellationToken.None);

        Assert.That(_psn.TokenGrantTypes, Is.EqualTo(new[] { "grant_type=authorization_code", "grant_type=authorization_code" }));
    }

    [Test]
    public async Task FallsBackToTheNpssoWhenRefreshIsRejected()
    {
        var auth = CreateClient();
        await auth.GetAccessToken(CancellationToken.None);
        _psn.Token = body => body.Contains("grant_type=refresh_token")
            ? FakePsn.Json(HttpStatusCode.BadRequest, """{"error":"invalid_grant"}""")
            : FakePsn.Json(HttpStatusCode.OK, FakePsn.TokenResponse);

        _clock.Advance(TimeSpan.FromHours(2));
        Assert.That(await auth.GetAccessToken(CancellationToken.None), Is.EqualTo("access-1"));

        Assert.That(_psn.TokenGrantTypes, Is.EqualTo(new[] { "grant_type=authorization_code", "grant_type=refresh_token", "grant_type=authorization_code" }));
    }

    [Test]
    public async Task ExplainsHowToRenewARejectedNpssoAndPicksUpAReplacedFile()
    {
        var auth = CreateClient();
        _psn.Authorize = () => FakePsn.Redirect("com.scee.psxandroid.scecompcall://redirect/?error=login_required&error_code=4165");

        var exception = Assert.ThrowsAsync<PsnAuthException>(() => auth.GetAccessToken(CancellationToken.None));
        Assert.That(exception!.Message, Does.Contain("login_required"));
        Assert.That(exception.Message, Does.Contain(Path.GetFullPath(_npssoFile)));
        Assert.That(exception.Message, Does.Contain("ssocookie"));

        File.WriteAllText(_npssoFile, "npsso-two");
        _psn.Authorize = () => FakePsn.Redirect("com.scee.psxandroid.scecompcall://redirect/?code=v3.code");

        Assert.That(await auth.GetAccessToken(CancellationToken.None), Is.EqualTo("access-1"));
        Assert.That(_psn.Requests.Last(request => request.Cookie != null).Cookie, Is.EqualTo("npsso=npsso-two"));
    }

    [Test]
    public void UsesTheEnvironmentVariableWhenThereIsNoFile()
    {
        File.Delete(_npssoFile);
        Assert.That(CreateClient().IsConfigured, Is.False);

        Environment.SetEnvironmentVariable("ASPNETCORE_PSN_NPSSO", "npsso-env");
        Assert.That(CreateClient().IsConfigured, Is.True);
    }

    private PsnAuthClient CreateClient() => new(new FakePsnHttpClientFactory(_psn), NullLogger<PsnAuthClient>.Instance, _clock);
}
