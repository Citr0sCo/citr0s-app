using Citr0sApp.Api.Features.Activity;

namespace Citr0sApp.Api.Features.YearReview;

/// <summary>
/// Maps each store's genre names onto one shared list, so a Steam "RPG", a PSN
/// "ROLE_PLAYING_GAMES" and an Xbox "Role playing" count as the same genre.
/// </summary>
public static class GenreNames
{
    // Checked in order; the first match names the genre. Store labels that are not genres
    // (Free to Play, Early Access, PSN's "UNIQUE", ...) match nothing and are dropped.
    private static readonly (string Contains, string Genre)[] Rules =
    {
        ("role", "RPG"),
        ("rpg", "RPG"),
        ("massively", "MMO"),
        ("mmo", "MMO"),
        ("battle arena", "MOBA"),
        ("shoot", "Shooter"),
        ("fps", "Shooter"),
        ("racing", "Racing"),
        ("driving", "Racing"),
        ("flying", "Racing"),
        ("sport", "Sports"),
        ("fight", "Fighting"),
        ("strateg", "Strategy"),
        ("simulat", "Simulation"),
        ("puzzle", "Puzzle"),
        ("trivia", "Puzzle"),
        ("quiz", "Puzzle"),
        ("platform", "Platformer"),
        ("horror", "Horror"),
        ("music", "Music"),
        ("rhythm", "Music"),
        ("family", "Family"),
        ("kids", "Family"),
        ("party", "Family"),
        ("card", "Card & board"),
        ("board", "Card & board"),
        ("arcade", "Arcade"),
        ("casual", "Casual"),
        ("indie", "Indie"),
        ("adventure", "Adventure"),
        ("action", "Action")
    };

    private static readonly string[] Separators = { PlaytimeSnapshotStore.GenreSeparator, "&", "/", ",", " and " };

    /// <summary>Normalises a stored genre list ("Action|RPG", "Action & adventure", "MUSIC/RHYTHM") into distinct shared names.</summary>
    public static List<string> Normalize(string? genres)
    {
        if (string.IsNullOrWhiteSpace(genres))
            return new List<string>();

        return genres
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.Replace('_', ' ').ToLowerInvariant())
            .Select(part => Rules.Where(rule => part.Contains(rule.Contains, StringComparison.Ordinal)).Select(rule => rule.Genre).FirstOrDefault())
            .OfType<string>()
            .Distinct()
            .ToList();
    }
}
