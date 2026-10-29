using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.Responses.Consent;
using GDPRScanner.Shared.DTOs.Consent;
using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Shared.DTOs.Network;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Consent;

// Returns stored Reject evidence and BeforeConsent comparisons for a known scan.
// Invalid IDs return 400, unknown scans return 404 and known scans without results return Reject=null

[ApiController]
[Route("api/scans")]
public sealed class AcceptController(AcceptResultService results, IScanStateStore scans) : ControllerBase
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

        var result = await results.GetAsync(id, cancellationToken);
        var comparison = result?.Comparison;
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
                Cookies = result.Scenario.Cookies.Select(MapCookie).ToArray(),
                NetworkRequests = result.Scenario.NetworkRequests.Select(MapRequest).ToArray(),
                // Preserve null instead of fabricating an empty comparison after failure.
                Comparison = comparison is null ? null : new AcceptComparisonDto
                {
                    AddedCookies = comparison.AddedCookies.Select(MapCookie).ToArray(),
                    RemovedCookies = comparison.RemovedCookies.Select(MapCookie).ToArray(),
                    RemainingCookies = comparison.RemainingCookies.Select(MapCookie).ToArray(),
                    AddedRequests = comparison.AddedRequests.Select(MapRequest).ToArray(),
                    RemovedRequests = comparison.RemovedRequests.Select(MapRequest).ToArray(),
                    RemainingRequests = comparison.RemainingRequests.Select(MapRequest).ToArray()
                }
            }
        });
    }

    // Reuse the existing public observation contracts in both raw data and comparisons.
    private static CookieObservationDto MapCookie(CookieObservation cookie) => new()
    {
        Id = cookie.Id,
        Name = cookie.Name,
        Domain = cookie.Domain,
        Path = cookie.Path,
        Secure = cookie.Secure,
        HttpOnly = cookie.HttpOnly,
        SameSite = cookie.SameSite,
        ExpiresAtUtc = cookie.ExpiresAtUtc,
        ConsentState = cookie.ConsentState.ToString(),
        PartyType = cookie.PartyType.ToString()
    };

    private static NetworkRequestObservationDto MapRequest(NetworkRequestObservation request) => new()
    {
        Id = request.Id,
        RequestUrl = request.RequestUrl,
        Domain = request.Domain,
        ResourceType = request.ResourceType,
        ConsentState = request.ConsentState.ToString(),
        PartyType = request.PartyType.ToString(),
        OccurrenceCount = request.OccurrenceCount
    };
}
