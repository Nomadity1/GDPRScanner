using GDPRScanner.Api.Mapping;
using GDPRScanner.Shared.Responses.Network;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Application.Abstractions.Scanning;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Network;

[ApiController]
[Route("api/scans/{scanId:guid}/network")]
public sealed class NetworkController(
    NetworkResultService results,
    IScanStateStore scanStateStore) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(
        typeof(NetworkObservationsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NetworkObservationsResponse>> Get(
        Guid scanId,
        CancellationToken cancellationToken)
    {
        var scan = scanStateStore.Get(scanId);

        if (scan is null)
        {
            return NotFound(new
            {
                message = "Scan not found."
            });
        }

        try
        {
            var observations = await results.GetAsync(
                scanId,
                cancellationToken);

            return Ok(new NetworkObservationsResponse
            {
                ScanId = scanId,

                Observations = observations.Select(TrackingObservationMapper.MapRequest).ToArray()
            });
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            // Treat client-aborted polling/fetch requests as non-errors.
            return new EmptyResult();
        }
    }
}