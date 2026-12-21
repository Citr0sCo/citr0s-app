using Citr0sApp.Api.Features.Images;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.Images;

[TestFixture]
public sealed class GameImageControllerTests
{
    [TestCase("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/20/header.jpg")]
    [TestCase("https://media.steampowered.com/steamcommunity/public/images/apps/20/abc.jpg")]
    [TestCase("https://image.api.playstation.com/vulcan/ap/rnd/gta.png")]
    [TestCase("https://psn-rsc.prod.dl.playstation.net/psn-rsc/avatar.png")]
    [TestCase("https://images-eds-ssl.xboxlive.com/image?url=pic&format=png")]
    [TestCase("https://store-images.s-microsoft.com/image/apps.hero?w=960")]
    [TestCase("https://atum-img-lp1.cdn.nintendo.net/i/c/0123456789abcdef_256")]
    public void AllowsTheGamePlatformsImageHosts(string url)
    {
        Assert.That(GameImageController.IsAllowed(url, out var uri), Is.True);
        Assert.That(uri.ToString(), Is.EqualTo(new Uri(url).ToString()));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("/api/activity")]
    [TestCase("http://image.api.playstation.com/vulcan/gta.png")]
    [TestCase("https://image.api.playstation.com:8443/vulcan/gta.png")]
    [TestCase("https://user@image.api.playstation.com/vulcan/gta.png")]
    [TestCase("https://evilsteamstatic.com/a.jpg")]
    [TestCase("https://image.api.playstation.com.evil.example/a.jpg")]
    [TestCase("https://localhost/a.jpg")]
    [TestCase("https://127.0.0.1/a.jpg")]
    [TestCase("file:///etc/passwd")]
    public void RefusesEverythingElse(string? url)
    {
        Assert.That(GameImageController.IsAllowed(url, out _), Is.False);
    }
}
