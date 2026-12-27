using Citr0sApp.Api.Features.Sources;
using Citr0sApp.Api.Features.UptimeKuma.Types;
using Microsoft.AspNetCore.Mvc;

namespace Citr0sApp.Api.Features.UptimeKuma;

/// <summary>Serves Uptime Kuma's status as last polled; never calls Uptime Kuma.</summary>
[ApiController]
[Route("api/uptime-kuma")]
public sealed class UptimeKumaController : ControllerBase
{
    private readonly SourceSnapshots _snapshots;

    public UptimeKumaController(SourceSnapshots snapshots)
    {
        _snapshots = snapshots;
    }

    [HttpGet("status")]
    public async Task<UptimeKumaStatusResponse> GetStatus(CancellationToken cancellationToken)
    {
        return await _snapshots.Get<UptimeKumaStatusResponse>(SourceKeys.UptimeKumaStatus, cancellationToken)
            ?? new UptimeKumaStatusResponse { RetrievedAt = DateTimeOffset.MinValue };
    }
}
