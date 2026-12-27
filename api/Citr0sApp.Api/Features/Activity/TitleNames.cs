namespace Citr0sApp.Api.Features.Activity;

public static class TitleNames
{
    /// <summary>
    /// Letters and digits only, lower case: "Grand Theft Auto® VI" and "grand theft auto VI" match.
    /// Joins a PSN game (PPSA...) to its trophy set (NPWR...), which only share a name.
    /// </summary>
    public static string ForMatching(string title) =>
        new(title.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}
