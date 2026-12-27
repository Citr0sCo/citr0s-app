using System.Text.Json;
using System.Web;

namespace Citr0sApp.Api.Features.Activity;

public sealed class PsnAuthException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Turns the owner's NPSSO cookie into PSN access tokens, using the same OAuth client as the
/// PlayStation app. Measured behaviour (December 2026): access tokens last 1 hour; the refresh
/// token lasts 10 days from sign-in and refreshing does NOT extend it; using the NPSSO does not
/// renew the NPSSO either. So this refreshes while it can and otherwise signs in again from the
/// NPSSO, which keeps working until the NPSSO itself expires (about 2 months) or is revoked.
/// The NPSSO is read from a file on every sign-in, so it can be replaced without a restart.
/// </summary>
public sealed class PsnAuthClient
{
    public const string DefaultNpssoFile = "assets/psn-npsso.txt";

    private const string AuthBaseUrl = "https://ca.account.sony.com/api/authz/v3/oauth";
    private const string ClientId = "09515159-7237-4370-9b40-3806e67c0891";
    private const string ClientBasicAuth = "MDk1MTUxNTktNzIzNy00MzcwLTliNDAtMzgwNmU2N2MwODkxOnVjUGprYTV0bnRCMktxc1A=";
    private const string RedirectUri = "com.scee.psxandroid.scecompcall://redirect";
    private const string Scope = "psn:mobile.v2.core psn:clientapp";
    private static readonly TimeSpan ExpiryMargin = TimeSpan.FromMinutes(5);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<PsnAuthClient> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly string _npssoFile;
    private readonly string? _npssoFromEnvironment;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private string? _accessToken;
    private DateTime _accessTokenExpiresAt;
    private string? _refreshToken;
    private DateTime _refreshTokenExpiresAt;

    public PsnAuthClient(IHttpClientFactory httpClientFactory, ILogger<PsnAuthClient> logger, TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _timeProvider = timeProvider;
        var file = Environment.GetEnvironmentVariable("ASPNETCORE_PSN_NPSSO_FILE");
        _npssoFile = string.IsNullOrWhiteSpace(file) ? DefaultNpssoFile : file;
        _npssoFromEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_PSN_NPSSO");
    }

    public bool IsConfigured => ReadNpsso() != null;

    /// <summary>Drops the cached access token, e.g. after the API rejected it.</summary>
    public void InvalidateAccessToken() => _accessToken = null;

    public async Task<string> GetAccessToken(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = Now();
            if (_accessToken != null && now < _accessTokenExpiresAt - ExpiryMargin)
                return _accessToken;

            if (_refreshToken != null && now < _refreshTokenExpiresAt - ExpiryMargin)
            {
                try
                {
                    await RequestTokens(new Dictionary<string, string>
                    {
                        ["refresh_token"] = _refreshToken,
                        ["grant_type"] = "refresh_token",
                        ["token_format"] = "jwt",
                        ["scope"] = Scope
                    }, cancellationToken).ConfigureAwait(false);
                    return _accessToken!;
                }
                catch (PsnAuthException exception)
                {
                    _logger.LogWarning("PSN token refresh failed ({Reason}); signing in again from the NPSSO.", exception.Message);
                }
            }

            await SignInWithNpsso(cancellationToken).ConfigureAwait(false);
            return _accessToken!;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task SignInWithNpsso(CancellationToken cancellationToken)
    {
        var npsso = ReadNpsso() ?? throw new PsnAuthException(
            $"No NPSSO is configured. Save it to {Path.GetFullPath(_npssoFile)} or set ASPNETCORE_PSN_NPSSO.");

        var query = $"access_type=offline&client_id={ClientId}&redirect_uri={Uri.EscapeDataString(RedirectUri)}&response_type=code&scope={Uri.EscapeDataString(Scope)}";
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{AuthBaseUrl}/authorize?{query}");
        request.Headers.Add("Cookie", $"npsso={npsso}");

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new PsnAuthException("Could not reach Sony's sign-in service.", exception);
        }

        using (response)
        {
            var location = response.Headers.Location;
            var parameters = location == null ? null : HttpUtility.ParseQueryString(location.IsAbsoluteUri ? location.Query : new Uri(new Uri("https://localhost"), location).Query);
            var code = parameters?["code"];

            if (string.IsNullOrEmpty(code))
            {
                var error = parameters?["error"] ?? $"HTTP {(int)response.StatusCode} without a redirect";
                var message = $"Sony rejected the NPSSO ({error}). It has probably expired or been revoked (password change, sign out of all devices). " +
                              $"Sign in at https://www.playstation.com, open https://ca.account.sony.com/api/v1/ssocookie and save the npsso value to {Path.GetFullPath(_npssoFile)}; " +
                              "it is read again on the next poll, no restart needed.";
                _logger.LogError("PSN sign-in failed: {Message}", message);
                throw new PsnAuthException(message);
            }

            await RequestTokens(new Dictionary<string, string>
            {
                ["code"] = code,
                ["redirect_uri"] = RedirectUri,
                ["grant_type"] = "authorization_code",
                ["token_format"] = "jwt"
            }, cancellationToken).ConfigureAwait(false);
        }

        _logger.LogInformation("Signed in to PSN from the NPSSO; this session's refresh token is valid until {RefreshTokenExpiresAt:u}.", _refreshTokenExpiresAt);
    }

    private async Task RequestTokens(Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{AuthBaseUrl}/token") { Content = new FormUrlEncodedContent(form) };
        request.Headers.Add("Authorization", $"Basic {ClientBasicAuth}");

        try
        {
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new PsnAuthException($"Sony's token endpoint returned HTTP {(int)response.StatusCode} ({ReadError(body)}).");

            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var now = Now();
            _accessToken = root.GetProperty("access_token").GetString();
            _accessTokenExpiresAt = now.AddSeconds(root.GetProperty("expires_in").GetInt32());
            _refreshToken = root.GetProperty("refresh_token").GetString();
            _refreshTokenExpiresAt = now.AddSeconds(root.GetProperty("refresh_token_expires_in").GetInt32());
        }
        catch (Exception exception) when ((exception is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException) || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new PsnAuthException($"Could not read PSN tokens: {exception.Message}", exception);
        }
    }

    private static string ReadError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("error", out var error) ? error.ToString() : "no error code";
        }
        catch (JsonException)
        {
            return "no error code";
        }
    }

    private string? ReadNpsso()
    {
        try
        {
            if (File.Exists(_npssoFile))
            {
                var fromFile = File.ReadAllText(_npssoFile).Trim();
                if (fromFile.Length > 0)
                    return fromFile;
            }
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Could not read the NPSSO file {NpssoFile}.", Path.GetFullPath(_npssoFile));
        }

        return string.IsNullOrWhiteSpace(_npssoFromEnvironment) ? null : _npssoFromEnvironment.Trim();
    }

    /// <summary>
    /// Named client registered without redirects or a cookie container: Sony answers the authorize
    /// call with a redirect to the app's custom scheme that must be read, not followed, and the
    /// NPSSO is sent as a raw Cookie header.
    /// </summary>
    public const string HttpClientName = "psn-auth";

    private HttpClient CreateClient()
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        client.Timeout = TimeSpan.FromSeconds(20);
        return client;
    }

    private DateTime Now() => _timeProvider.GetUtcNow().UtcDateTime;
}
