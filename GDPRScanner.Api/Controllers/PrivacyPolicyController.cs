using GDPRScanner.Application.Services;
using GDPRScanner.Shared.DTOs;
using GDPRScanner.Shared.Responses;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers;

[ApiController]
[Route("api/scans")]
public class PrivacyPolicyController(PrivacyPolicyResultService results) : ControllerBase
{
    [HttpGet("{scanId}/privacy-policy")]
    public ActionResult<PrivacyPolicyResultResponse> Get(string scanId)
    {
        if (!Guid.TryParse(scanId, out var id))
            return BadRequest(new { message = "Invalid scan ID." });

        var result = results.Get(id);
        if (result is null)
            return NotFound(new { message = "Scan not found." });

        var observation = result.Policy?.Observation;
        var content = result.Policy?.Content;

        // Map domain data to the public response without exposing policy text.
        return Ok(new PrivacyPolicyResultResponse
        {
            ScanId = result.Scan.Id,
            ScannedUrl = result.Scan.Url,
            Status = result.Scan.Status,
            ErrorMessage = result.Scan.ErrorMessage,
            Policy = observation is null ? null : new PrivacyPolicyDto
            {
                ScanId = observation.ScanId,
                SourcePageUrl = observation.SourcePageUrl,
                DetectionStatus = observation.DetectionStatus.ToString(),
                PolicyUrl = observation.PolicyUrl,
                FinalUrl = content?.FinalUrl,
                PageTitle = content?.PageTitle,
                RetrievalStatus = observation.RetrievalStatus.ToString(),
                ErrorMessage = observation.ErrorMessage
            }
        });
    }
}
