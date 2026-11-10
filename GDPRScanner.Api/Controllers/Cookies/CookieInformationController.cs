using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Shared.Enums;
using GDPRScanner.Shared.Responses.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Cookies;

[ApiController]
[Route("api/scans/{scanId:guid}/cookie-information")]
public sealed class CookieInformationController(IScanStateStore scans) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(CookieInformationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<CookieInformationResponse> Get(Guid scanId)
    {
        var scan = scans.Get(scanId);
        if (scan is null)
            return NotFound(new { message = "Scan not found." });

        // Only publish the observation once scan completion has been confirmed.
        var observation = scan.Status == ScanStatus.Completed
            ? scan.CookieInformationObservation
            : null;

        return Ok(new CookieInformationResponse
        {
            ScanId = scan.Id,
            ScannedUrl = scan.Url,
            Status = scan.Status,
            CookieInformation = observation is null ? null : new CookieInformationDto
            {
                DetectionStatus = observation.DetectionStatus.ToString(),
                SourcePageUrl = observation.SourcePageUrl,
                InformationUrl = observation.InformationUrl,
                MatchedLinkText = observation.MatchedLinkText
            }
        });
    }
}
