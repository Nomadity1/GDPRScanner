using GDPRScanner.Api.Mapping;
using GDPRScanner.Shared.Responses.Cookies;
using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Shared.Enums;
using GDPRScanner.Application.Abstractions.Scanning;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Cookies;

[ApiController]
[Route("api/scans/{scanId:guid}/cookies")]
public sealed class CookieController(
    CookieResultService results,
    NetworkResultService networkResults,
    IScanStateStore scanStateStore) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(
        typeof(CookieObservationsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CookieObservationsResponse>> Get(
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

            var requests = observations.Count > 0
                ? await networkResults.GetAsync(scanId, cancellationToken)
                : [];

            return Ok(new CookieObservationsResponse
            {
                ScanId = scanId,
                BeforeChoiceCookieSnapshotCount = scan.Status == ScanStatus.Completed ? scan.BeforeChoiceCookieSnapshotCount : null,

                Observations = TrackingObservationMapper.MapMeasuredCookies(observations, requests, ConsentState.BeforeConsent)
            });
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            // Treat client-aborted polling/fetch requests as non-errors.
            return new EmptyResult();
        }
    }
}