using GDPRScanner.Api.Mapping;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.Responses.Consent;
using GDPRScanner.Shared.DTOs.Consent;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Consent;

// Returns stored Reject evidence and BeforeConsent comparisons for a known scan.
// Invalid IDs return 400, unknown scans return 404 and known scans without results return Reject=null

[ApiController]
[Route("api/scans")]
public sealed class AcceptController(
    AcceptResultService results,
    IScanStateStore scans,
    NetworkResultService networkResults) : ControllerBase
{
    [HttpGet("{scanId}/accept")]
    [ProducesResponseType(typeof(AcceptResultResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AcceptResultResponse>> Get(string scanId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(scanId, out var id))
            return BadRequest(new { message = "Invalid scan ID." });

        var scan = scans.Get(id);
        if (scan is null)
            return NotFound(new { message = "Scan not found." });

        try
        {
            var result = await results.GetAsync(id, cancellationToken);
            var comparison = result?.Comparison;
            var baselineRequests = result?.Scenario.Status == AcceptScenarioStatus.Completed && result.Scenario.Cookies.Count > 0
                ? await networkResults.GetAsync(id, cancellationToken)
                : [];
            return Ok(new AcceptResultResponse
            {
                ScanId = scan.Id,
                ScannedUrl = scan.Url,
                Status = scan.Status,
                ErrorMessage = scan.ErrorMessage,
                Accept = result is null ? null : new AcceptScenarioDto
                {
                    Status = result.Scenario.Status.ToString(),
                    AcceptanceMethod = result.Scenario.AcceptanceMethod.ToString(),
                    ErrorMessage = result.Scenario.ErrorMessage,
                    Cookies = result.Scenario.Status == AcceptScenarioStatus.Completed
                        ? TrackingObservationMapper.MapMeasuredCookies(
                            result.Scenario.Cookies, result.Scenario.NetworkRequests, ConsentState.Accepted, baselineRequests)
                        : result.Scenario.Cookies.Select(TrackingObservationMapper.MapCookie).ToArray(),
                    NetworkRequests = result.Scenario.NetworkRequests.Select(TrackingObservationMapper.MapRequest).ToArray(),
                    // Preserve null instead of fabricating an empty comparison after failure.
                    Comparison = comparison is null ? null : new AcceptComparisonDto
                    {
                        AddedCookies = comparison.AddedCookies.Select(TrackingObservationMapper.MapCookie).ToArray(),
                        RemovedCookies = comparison.RemovedCookies.Select(TrackingObservationMapper.MapCookie).ToArray(),
                        RemainingCookies = comparison.RemainingCookies.Select(TrackingObservationMapper.MapCookie).ToArray(),
                        AddedRequests = comparison.AddedRequests.Select(TrackingObservationMapper.MapRequest).ToArray(),
                        RemovedRequests = comparison.RemovedRequests.Select(TrackingObservationMapper.MapRequest).ToArray(),
                        RemainingRequests = comparison.RemainingRequests.Select(TrackingObservationMapper.MapRequest).ToArray()
                    }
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
