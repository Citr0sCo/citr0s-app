using System.Net;
using System.Text;
using System.Text.Json;

namespace Citr0sApp.Api.Features.Activity;

public sealed class IgdbAuthException(string message) : Exception(message);

/// <summary>
/// Queries IGDB (api.igdb.com), Twitch's game database, with the app credentials in
/// ASPNETCORE_IGDB_CLIENT_ID and ASPNETCORE_IGDB_CLIENT_SECRET (a free Twitch developer
/// application). The app access token lasts about two months and is renewed when it expires or
/// IGDB rejects it. Used only for read-only lookups.
/// </summary>
public sealed class IgdbClient
{
    private const string TokenUrl = "https://id.twitch.tv/oauth2/token";
    private const string ApiUrl = "https://api.igdb.com/v4/";
    private static readonly TimeSpan ExpiryMargin = TimeSpan.FromHours(1);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly string? _clientId;
    private readonly string? _clientSecret;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private string? _accessToken;
    private DateTime _accessTokenExpiresAt;

    public IgdbClient(IHttpClientFactory httpClientFactory, TimeProvider timeProvider)
        : this(httpClientFactory, timeProvider,
            Environment.GetEnvironmentVariable("ASPNETCORE_IGDB_CLIENT_ID"),
            Environment.GetEnvironmentVariable("ASPNETCORE_IGDB_CLIENT_SECRET"))
    {
    }

    public IgdbClient(IHttpClientFactory httpClientFactory, TimeProvider timeProvider, string? clientId, string? clientSecret)
    {
        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider;
        _clientId = string.IsNullOrWhiteSpace(clientId) ? null : clientId.Trim();
        _clientSecret = string.IsNullOrWhiteSpace(clientSecret) ? null : clientSecret.Trim();
    }

    /// <summary>True when both the client ID and secret are set.</summary>
    public bool IsConfigured => _clientId != null && _clientSecret != null;

    /// <summary>Runs an IGDB query (Apicalypse, e.g. <c>fields name; where id = 1;</c>) against an endpoint such as "games".</summary>
    public async Task<JsonDocument> Query(string endpoint, string query, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var token = await GetAccessToken(cancellationToken).ConfigureAwait(false);
            using var request = new HttpRequestMessage(HttpMethod.Post, ApiUrl + endpoint)
            {
                Content = new StringContent(query, Encoding.UTF8, "text/plain")
            };
            request.Headers.Add("Client-ID", _clientId);
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            request.Headers.Accept.ParseAdd("application/json");

            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(15);
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                _accessToken = null;
                continue;
            }

            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<string> GetAccessToken(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            if (_accessToken != null && now < _accessTokenExpiresAt - ExpiryMargin)
                return _accessToken;

            if (!IsConfigured)
                throw new IgdbAuthException("IGDB is not configured: set ASPNETCORE_IGDB_CLIENT_ID and ASPNETCORE_IGDB_CLIENT_SECRET.");

            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(15);
            using var response = await client.PostAsync(TokenUrl, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _clientId!,
                ["client_secret"] = _clientSecret!,
                ["grant_type"] = "client_credentials"
            }), cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new IgdbAuthException($"Twitch sign-in for IGDB failed with {(int)response.StatusCode}: check ASPNETCORE_IGDB_CLIENT_ID and ASPNETCORE_IGDB_CLIENT_SECRET.");

            using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), cancellationToken: cancellationToken).ConfigureAwait(false);
            var token = body.RootElement.TryGetProperty("access_token", out var value) ? value.GetString() : null;
            if (string.IsNullOrEmpty(token))
                throw new IgdbAuthException("Twitch sign-in for IGDB returned no access token.");

            var expiresIn = body.RootElement.TryGetProperty("expires_in", out var expiry) && expiry.TryGetInt64(out var seconds) ? seconds : 3600;
            _accessToken = token;
            _accessTokenExpiresAt = now.AddSeconds(expiresIn);
            return _accessToken;
        }
        finally
        {
            _lock.Release();
        }
    }
}
