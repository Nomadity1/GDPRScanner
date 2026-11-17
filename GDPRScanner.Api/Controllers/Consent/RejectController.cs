using GDPRScanner.Api.Mapping;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Shared.Responses.Consent;
using GDPRScanner.Shared.DTOs.Consent;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Application.Abstractions.Scanning;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Consent;

/// <summary>
/// Returns stored Reject evidence and BeforeConsent comparisons for a known scan.
/// Invalid IDs return 400, unknown scans return 404 and known scans without results return Reject=null.
/// </summary>
[ApiController]
[Route("api/scans")]
public sealed class RejectController(
    RejectResultService results,
    IScanStateStore scans,
    NetworkResultService networkResults) : ControllerBase
{
    [HttpGet("{scanId}/reject")]
    [ProducesResponseType(typeof(RejectResultResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RejectResultResponse>> Get(string scanId, CancellationToken cancellationToken)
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
            var baselineRequests = result?.Scenario.Status == RejectScenarioStatus.Completed && result.Scenario.Cookies.Count > 0
                ? await networkResults.GetAsync(id, cancellationToken)
                : [];
            return Ok(new RejectResultResponse
            {
                ScanId = scan.Id,
                ScannedUrl = scan.Url,
                Status = scan.Status,
                ErrorMessage = scan.ErrorMessage,
                Reject = result is null ? null : new RejectScenarioDto
                {
                    Status = result.Scenario.Status.ToString(),
                    RejectionMethod = result.Scenario.RejectionMethod.ToString(),
                    ErrorMessage = result.Scenario.ErrorMessage,
                    Cookies = result.Scenario.Status == RejectScenarioStatus.Completed
                        ? TrackingObservationMapper.MapMeasuredCookies(
                            result.Scenario.Cookies, result.Scenario.NetworkRequests, ConsentState.Rejected, baselineRequests)
                        : result.Scenario.Cookies.Select(TrackingObservationMapper.MapCookie).ToArray(),
                    NetworkRequests = result.Scenario.NetworkRequests.Select(TrackingObservationMapper.MapRequest).ToArray(),
                    // Preserve null instead of fabricating an empty comparison after failure.
                    Comparison = comparison is null ? null : new RejectComparisonDto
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
