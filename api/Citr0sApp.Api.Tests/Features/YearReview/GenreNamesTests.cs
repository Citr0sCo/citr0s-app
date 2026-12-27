using Citr0sApp.Api.Features.YearReview;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.YearReview;

[TestFixture]
public sealed class GenreNamesTests
{
    [TestCase("ROLE_PLAYING_GAMES", "RPG")]
    [TestCase("RPG", "RPG")]
    [TestCase("Role playing", "RPG")]
    [TestCase("SHOOTER", "Shooter")]
    [TestCase("MUSIC/RHYTHM", "Music")]
    [TestCase("SIMULATOR", "Simulation")]
    [TestCase("Massively Multiplayer", "MMO")]
    [TestCase("Puzzle & trivia", "Puzzle")]
    [TestCase("Racing & flying", "Racing")]
    public void MapsEachStoresNamesOntoOneList(string stored, string expected)
    {
        Assert.That(GenreNames.Normalize(stored), Is.EqualTo(new[] { expected }));
    }

    [Test]
    public void SplitsCombinedGenresAndRemovesDuplicates()
    {
        Assert.That(GenreNames.Normalize("Action & adventure|Shooter|Action"), Is.EqualTo(new[] { "Action", "Adventure", "Shooter" }));
    }

    [TestCase("Free to Play|Early Access")]
    [TestCase("UNIQUE")]
    [TestCase("")]
    [TestCase(null)]
    public void DropsLabelsThatAreNotGenres(string? stored)
    {
        Assert.That(GenreNames.Normalize(stored), Is.Empty);
    }
}
