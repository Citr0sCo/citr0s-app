using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;

namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Saves each platform's profile and gamerscore whenever a poll reads them, and fills them in
/// from the saved copy when a poll could not, so a restart during a throttled stretch does not
/// hide the dashboard's profile badge.
/// </summary>
public sealed class PlatformProfileStore
{
    private readonly DatabaseContext _context;

    public PlatformProfileStore(DatabaseContext context)
    {
        _context = context;
    }

    public async Task SaveOrRestore(string platform, ActivityPollResult result, DateTime now, CancellationToken cancellationToken)
    {
        var saved = await _context.PlatformProfiles.FindAsync(new object[] { platform }, cancellationToken).ConfigureAwait(false);
        var gamerscore = result.Library?.Gamerscore;

        if (result.Profile != null)
        {
            if (saved == null)
            {
                saved = new PlatformProfileRecord { Platform = platform };
                _context.PlatformProfiles.Add(saved);
            }

            saved.Name = result.Profile.Name;
            saved.Url = result.Profile.Url;
            saved.AvatarUrl = result.Profile.AvatarUrl;
            saved.Gamerscore = gamerscore ?? saved.Gamerscore;
            saved.UpdatedAt = now;
            await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (saved == null)
            return;

        if (gamerscore.HasValue)
        {
            saved.Gamerscore = gamerscore;
            await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        else if (result.Library != null && saved.Gamerscore.HasValue)
        {
            result.Library.Gamerscore = saved.Gamerscore;
        }

        // Presence comes with the profile lookup, so it is unknown here: the newest game played stands in for last online.
        result.Profile = new PlatformProfile
        {
            Name = saved.Name,
            Url = saved.Url,
            AvatarUrl = saved.AvatarUrl,
            LastOnline = result.Entries.Max(entry => entry.LastPlayed)
        };
    }
}
