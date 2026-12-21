using Microsoft.AspNetCore.Mvc;

namespace Citr0sApp.Api.Features.Images;

/// <summary>
/// Passes game artwork and avatars through from the platforms' own image hosts. The browser can
/// only read an image's pixels (to pick colours from it) when it is served with CORS headers,
/// which PlayStation and Xbox images are not; served from here they are same-origin.
/// Only HTTPS links to the hosts below are fetched, redirects are not followed, and only images
/// are returned, so this cannot be used to reach anything else.
/// </summary>
[ApiController]
[Route("api/images")]
public class GameImageController : ControllerBase
{
    public const string HttpClientName = "game-images";
    public const long MaxBytes = 8 * 1024 * 1024;

    private static readonly string[] AllowedHostSuffixes =
    {
        ".steamstatic.com",
        ".steampowered.com",
        "image.api.playstation.com",
        "psn-rsc.prod.dl.playstation.net",
        "images-eds-ssl.xboxlive.com",
        "store-images.s-microsoft.com",
        ".cdn.nintendo.net",
        "images.igdb.com"
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<GameImageController> _logger;

    public GameImageController(IHttpClientFactory httpClientFactory, ILogger<GameImageController> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public static bool IsAllowed(string? url, out Uri uri)
    {
        uri = null!;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed) || parsed.Scheme != Uri.UriSchemeHttps || !parsed.IsDefaultPort || !string.IsNullOrEmpty(parsed.UserInfo))
            return false;

        var host = parsed.IdnHost.ToLowerInvariant();
        if (!AllowedHostSuffixes.Any(allowed => allowed.StartsWith('.') ? host.EndsWith(allowed, StringComparison.Ordinal) : host == allowed))
            return false;

        uri = parsed;
        return true;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? url, CancellationToken cancellationToken)
    {
        if (!IsAllowed(url, out var uri))
            return BadRequest();

        var client = _httpClientFactory.CreateClient(HttpClientName);
        try
        {
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (!response.IsSuccessStatusCode || contentType == null || !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                || response.Content.Headers.ContentLength > MaxBytes)
                return NotFound();

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > MaxBytes)
                    return NotFound();
                buffer.Write(chunk, 0, read);
            }

            Response.Headers.CacheControl = "public, max-age=86400";
            return File(buffer.ToArray(), contentType);
        }
        catch (Exception exception) when ((exception is HttpRequestException or TaskCanceledException) && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation(exception, "Fetching game image {Host}{Path} failed.", uri.Host, uri.AbsolutePath);
            return NotFound();
        }
    }
}
