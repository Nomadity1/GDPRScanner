using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Shared.Responses.Consent;
using Microsoft.AspNetCore.Mvc;

// Controller to return consent FINDINGS from the rules engine
namespace GDPRScanner.Api.Controllers.Consent;

[ApiController]
[Route("api/scans/{scanId:guid}/consent-findings")]
public sealed class ConsentFindingsController : ControllerBase
{
    private readonly IFindingStore _findingStore;

    public ConsentFindingsController(IFindingStore findingStore)
    {
        _findingStore = findingStore;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<ConsentFindingResponse>>>
        GetConsentFindingsAsync(
            Guid scanId,
            CancellationToken cancellationToken)
    {
        var findings = await _findingStore.GetAsync(
            scanId,
            cancellationToken);

        var response = findings
            .Where(finding =>
                finding.RuleId.StartsWith(
                    "CONSENT-",
                    StringComparison.Ordinal))
            .Select(finding => new ConsentFindingResponse
            {
                RuleId = finding.RuleId,
                Type = finding.Type.ToString(),
                Title = finding.Title,
                Description = finding.Description,
                SupportingObservationIds =
                    finding.SupportingObservationIds.ToArray()
            })
            .ToArray();

        return Ok(response);
    }
}