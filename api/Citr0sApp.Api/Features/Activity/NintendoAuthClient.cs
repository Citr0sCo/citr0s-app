using System.Net.Http.Json;
using System.Text.Json;

namespace Citr0sApp.Api.Features.Activity;

public sealed class NintendoAuthException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Turns the owner's Nintendo session token into short-lived ID tokens for the Nintendo Switch
/// Parental Controls API, the way that app does. The session token comes from a one-time sign-in
/// (see the README) and lasts for years; it is read from a file on every sign-in, so it can be
/// replaced without a restart.
/// </summary>
public sealed class NintendoAuthClient
{
    public const string DefaultSessionTokenFile = "assets/nintendo-session-token.txt";

    /// <summary>The Parental Controls app's OAuth client.</summary>
    public const string ClientId = "54789befb391a838";

    private const string TokenUrl = "https://accounts.nintendo.com/connect/1.0.0/api/token";
    private const string GrantType = "urn:ietf:params:oauth:grant-type:jwt-bearer-session-token";
    private static readonly TimeSpan ExpiryMargin = TimeSpan.FromMinutes(5);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly string _sessionTokenFile;
    private readonly string? _sessionTokenFromEnvironment;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private string? _idToken;
    private DateTime _idTokenExpiresAt;

    public NintendoAuthClient(IHttpClientFactory httpClientFactory, TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider;
        var file = Environment.GetEnvironmentVariable("ASPNETCORE_NINTENDO_SESSION_TOKEN_FILE");
        _sessionTokenFile = string.IsNullOrWhiteSpace(file) ? DefaultSessionTokenFile : file;
        _sessionTokenFromEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_NINTENDO_SESSION_TOKEN");
    }

    public bool IsConfigured => ReadSessionToken() != null;

    /// <summary>Drops the cached token, e.g. after the API rejected it.</summary>
    public void InvalidateToken() => _idToken = null;

    /// <summary>The ID token, which the Parental Controls API takes as its bearer token.</summary>
    public async Task<string> GetIdToken(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            if (_idToken != null && now < _idTokenExpiresAt - ExpiryMargin)
                return _idToken;

            var sessionToken = ReadSessionToken()
                ?? throw new NintendoAuthException("No Nintendo session token: set ASPNETCORE_NINTENDO_SESSION_TOKEN or put it in " + _sessionTokenFile + ".");

            var client = _httpClientFactory.CreateClient();
            using var response = await client.PostAsJsonAsync(TokenUrl, new Dictionary<string, string>
            {
                ["client_id"] = ClientId,
                ["grant_type"] = GrantType,
                ["session_token"] = sessionToken
            }, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                throw new NintendoAuthException($"Nintendo sign-in failed with {(int)response.StatusCode}: the session token may have been revoked; sign in again.");

            using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), cancellationToken: cancellationToken).ConfigureAwait(false);
            var idToken = body.RootElement.TryGetProperty("id_token", out var token) ? token.GetString() : null;
            if (string.IsNullOrEmpty(idToken))
                throw new NintendoAuthException("Nintendo sign-in returned no ID token.");

            var expiresIn = body.RootElement.TryGetProperty("expires_in", out var expiry) && expiry.TryGetInt32(out var seconds) ? seconds : 900;
            _idToken = idToken;
            _idTokenExpiresAt = now.AddSeconds(expiresIn);
            return _idToken;
        }
        finally
        {
            _lock.Release();
        }
    }

    private string? ReadSessionToken()
    {
        if (!string.IsNullOrWhiteSpace(_sessionTokenFromEnvironment))
            return _sessionTokenFromEnvironment.Trim();

        try
        {
            var token = File.Exists(_sessionTokenFile) ? File.ReadAllText(_sessionTokenFile).Trim() : null;
            return string.IsNullOrEmpty(token) ? null : token;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
