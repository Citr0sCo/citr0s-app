namespace Citr0sApp.Api.Features.Activity;

public interface IActivityProvider
{
    string Platform { get; }

    /// <summary>False when the provider's credentials are not set; the poller then skips it.</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Returns recently played titles, plus profile and library stats where the platform has them.
    /// Throws when the titles cannot be read; profile or library failures leave those null instead.
    /// </summary>
    Task<ActivityPollResult> Poll(CancellationToken cancellationToken);
}
