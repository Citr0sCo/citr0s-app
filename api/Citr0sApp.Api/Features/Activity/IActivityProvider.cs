namespace Citr0sApp.Api.Features.Activity;

public interface IActivityProvider
{
    string Platform { get; }

    /// <summary>False when the provider's credentials are not set; the poller then skips it.</summary>
    bool IsConfigured { get; }

    /// <summary>Returns recently played titles. Throws when the platform cannot be read.</summary>
    Task<List<ActivityEntry>> GetRecentActivity(CancellationToken cancellationToken);
}
