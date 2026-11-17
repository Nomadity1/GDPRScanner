using GDPRScanner.Shared.Responses.Consent;
using GDPRScanner.Shared.DTOs.Consent;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Abstractions.Scanning;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Consent;

[ApiController]
[Route("api/scans")]
public sealed class ConsentController(
    ConsentResultService results,
    IScanStateStore scans) : ControllerBase
{
    [HttpGet("{scanId}/consent")]
    [ProducesResponseType(typeof(AcceptResultResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AcceptResultResponse>> Get(
        string scanId,
        CancellationToken cancellationToken)
    {
        // Match the privacy-policy endpoint's handling of invalid and unknown IDs.
        if (!Guid.TryParse(scanId, out var id))
            return BadRequest(new { message = "Invalid scan ID." });

        var scan = scans.Get(id);
        if (scan is null)
            return NotFound(new { message = "Scan not found." });

        try
        {
            var observation = await results.GetAsync(id, cancellationToken);

            // Known scans return 200 even when no consent observation has been saved.
            // The frontend can use Status to distinguish pending and completed scans.
            return Ok(new AcceptResultResponse
            {
                ScanId = scan.Id,
                ScannedUrl = scan.Url,
                Status = scan.Status,
                ErrorMessage = scan.ErrorMessage,
                Consent = observation is null ? null : new ConsentObservationDto
                {
                    Id = observation.Id,
                    ScanId = observation.ScanId,
                    SourcePageUrl = observation.SourcePageUrl,
                    ObservedAtUtc = observation.ObservedAtUtc,
                    DetectionStatus = observation.DetectionStatus.ToString(),
                    AcceptControlDetected = observation.AcceptControlDetected,
                    RejectControlDetected = observation.RejectControlDetected,
                    SettingsControlDetected = observation.SettingsControlDetected,
                    PassiveConsentWordingDetected = observation.PassiveConsentWordingDetected,
                    PassiveConsentWordingText = observation.PassiveConsentWordingText,
                    ErrorMessage = observation.ErrorMessage
                }
            });
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            // Treat client-aborted polling/fetch requests as non-errors.
            return new EmptyResult();
        }
    }
}
