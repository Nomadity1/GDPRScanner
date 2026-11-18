using GDPRScanner.Shared.Responses.PrivacyPolicy;
using GDPRScanner.Shared.DTOs.PrivacyPolicy;
using GDPRScanner.Shared.DTOs.Findings;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Services.PrivacyPolicy;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.PrivacyPolicy;

[ApiController]
[Route("api/scans")]
public class PrivacyPolicyController(PrivacyPolicyResultService results)
    : ControllerBase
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

        // Map stored scan data to the public response.
        return Ok(new PrivacyPolicyResultResponse
        {
            ScanId = result.Scan.Id,
            ScannedUrl = result.Scan.Url,
            Status = result.Scan.Status,
            ErrorMessage = result.Scan.ErrorMessage,

            // Findings belong to the scan result.
            Findings = result.Policy?.Findings.Select(finding =>
                new FindingDto
                {
                    Id = finding.Id,
                    RuleId = finding.RuleId,
                    Type = finding.Type.ToString(),
                    Title = finding.Title,
                    Description = finding.Description,
                    FormFieldCategories = finding.FormFieldCategories,

                    // Include available evidence for each supporting observation.
                    Evidence = finding.SupportingObservationIds
                        .Select(observationId => new FindingEvidenceDto
                        {
                            ObservationId = observationId,
                            SourceUrl = observation?.Id == observationId
                                ? observation.SourcePageUrl
                                : null,
                            Text = observation?.Id == observationId
                                ? observation.MatchedLinkText
                                : null
                        }).ToArray()
                }).ToArray() ?? Array.Empty<FindingDto>(),

            // Policy detection and retrieval details are kept together.
            Policy = observation is null ? null : new PrivacyPolicyDto
            {
                ScanId = observation.ScanId,
                SourcePageUrl = observation.SourcePageUrl,
                DetectionStatus = observation.DetectionStatus.ToString(),
                PolicyUrl = observation.PolicyUrl,
                FinalUrl = content?.FinalUrl,
                PageTitle = content?.PageTitle,
                RetrievalStatus = observation.RetrievalStatus.ToString(),
                ErrorMessage = observation.ErrorMessage,
                Analysis = content?.AnalysisObservations
                    .Select(item => new PrivacyPolicyAnalysisObservationDto
                    {
                        Category = item.Category.ToString(),
                        Status = item.Status.ToString(),
                        EvidenceText = item.EvidenceText
                    })
                    .ToArray()
                    ?? Array.Empty<PrivacyPolicyAnalysisObservationDto>()
            }
        });
    }
}
