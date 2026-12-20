using System.Net;
using System.Text;

namespace HomeBoxLanding.Api.Tests.Features.Activity;

/// <summary>Fakes Sony's sign-in, token and game list endpoints by URL.</summary>
internal sealed class FakePsn : HttpMessageHandler
{
    public const string TokenResponse = """
        {"access_token":"access-1","token_type":"bearer","expires_in":3599,"scope":"psn:mobile.v2.core psn:clientapp",
         "id_token":"id","refresh_token":"refresh-1","refresh_token_expires_in":863999}
        """;

    public List<(string Url, string? Cookie, string? Authorization, string? Body)> Requests { get; } = new();

    public Func<HttpResponseMessage> Authorize { get; set; } = () => Redirect("com.scee.psxandroid.scecompcall://redirect/?code=v3.code&cid=abc");
    public Func<string, HttpResponseMessage> Token { get; set; } = _ => Json(HttpStatusCode.OK, TokenResponse);
    public Func<HttpResponseMessage> Titles { get; set; } = () => Json(HttpStatusCode.OK, """{"titles":[]}""");

    public IEnumerable<string?> TokenGrantTypes => Requests
        .Where(request => request.Url.EndsWith("/oauth/token", StringComparison.Ordinal))
        .Select(request => request.Body?.Split('&').FirstOrDefault(part => part.StartsWith("grant_type=", StringComparison.Ordinal)));

    public static HttpResponseMessage Redirect(string location)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Found);
        response.Headers.Location = new Uri(location);
        return response;
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.ToString();
        var cookie = request.Headers.TryGetValues("Cookie", out var cookies) ? cookies.Single() : null;
        var body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((url, cookie, request.Headers.Authorization?.ToString(), body));

        if (url.Contains("/oauth/authorize", StringComparison.Ordinal))
            return Authorize();
        if (url.EndsWith("/oauth/token", StringComparison.Ordinal))
            return Token(body ?? "");
        if (url.Contains("/gamelist/v2/users/me/titles", StringComparison.Ordinal))
            return Titles();

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}

internal sealed class FakePsnHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
}

internal sealed class ManualClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
