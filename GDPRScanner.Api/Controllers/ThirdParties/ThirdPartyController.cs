using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Services.ThirdParties;
using GDPRScanner.Domain.Entities.ThirdParties;

using GDPRScanner.Shared.DTOs.ThirdParties;
using GDPRScanner.Shared.Responses.ThirdParties;

using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.ThirdParties;

[ApiController]
[Route("api/scans/{scanId:guid}/third-parties")]
public sealed class ThirdPartyController(
    ThirdPartyResultService results, IScanStateStore scanStateStore, IPrivacyPolicyStore policies) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ThirdPartyServicesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ThirdPartyServicesResponse>> Get(
        Guid scanId, CancellationToken cancellationToken)
    {
        var scan = scanStateStore.Get(scanId);
        if (scan is null)
            return NotFound(new { message = "Scan not found." });

        try
        {
            var observations = await results.GetAsync(scanId, cancellationToken);
            var policy = policies.Get(scanId);
            var policyReferences = observations?
                .Select(item => item.KnownService)
                .OfType<KnownService>()
                .DistinctBy(service => service.Name, StringComparer.Ordinal)
                .Select(service =>
                {
                    var reference = ThirdPartyPolicyComparison.Compare(policy, service.Name, service.Category);
                    return new ThirdPartyPolicyReferenceDto(service.Name, reference.Status, reference.Excerpt, reference.SourceUrl);
                })
                .ToArray() ?? [];

            return Ok(new ThirdPartyServicesResponse
            {
                ScanId = scanId,
                ScannedUrl = scan.Url,
                Status = scan.Status,
                ErrorMessage = scan.ErrorMessage,
                PolicyReferences = policyReferences,
                ThirdPartyDomainCount = observations?.Select(item => item.Domain)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                KnownServiceCount = observations?.Where(item => item.ServiceName is not null)
                    .Select(item => item.ServiceName).Distinct(StringComparer.Ordinal).Count(),
                Observations = observations?.Select(item => new ThirdPartyServiceDto
                {
                    Id = item.Id,
                    Domain = item.Domain,
                    ConsentState = item.ConsentState.ToString(),
                    ObservationCount = item.ObservationCount,
                    RequestCount = item.RequestCount,
                    ServiceName = item.ServiceName,
                    ServiceCategory = item.ServiceCategory
                }).ToArray()
            });
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            // Treat client-aborted polling/fetch requests as non-errors.
            return new EmptyResult();
        }
    }
}
