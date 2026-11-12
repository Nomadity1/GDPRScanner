using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Shared.DTOs.Consent;
using GDPRScanner.Shared.Responses.Consent;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Consent;

[ApiController]
[Route("api/scans/{scanId:guid}/consent-findings")]
public sealed class ConsentFindingsController(
    IFindingStore findingStore,
    ICookieObservationStore cookieStore,
    INetworkObservationStore networkStore,
    IRejectResultStore rejectStore,
    IAcceptResultStore acceptStore,
    IConsentObservationStore consentStore) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<ConsentFindingResponse>>>
        GetConsentFindingsAsync(Guid scanId, CancellationToken cancellationToken)
    {
        var findings = (await findingStore.GetAsync(scanId, cancellationToken))
            .Where(finding => finding.RuleId.StartsWith("CONSENT-", StringComparison.Ordinal))
            .ToArray();

        if (findings.Length == 0)
            return Ok(Array.Empty<ConsentFindingResponse>());

        var evidenceById = await LoadEvidenceAsync(scanId, cancellationToken);
        var response = findings.Select(finding => new ConsentFindingResponse
        {
            RuleId = finding.RuleId,
            Type = finding.Type.ToString(),
            Title = finding.Title,
            Description = finding.Description,
            SupportingObservationIds = finding.SupportingObservationIds,
            Evidence = finding.SupportingObservationIds
                .Select(id => evidenceById.GetValueOrDefault(id))
                .OfType<ConsentFindingEvidenceDto>()
                .ToArray()
        }).ToArray();

        return Ok(response);
    }

    private async Task<Dictionary<Guid, ConsentFindingEvidenceDto>> LoadEvidenceAsync(
        Guid scanId, CancellationToken cancellationToken)
    {
        // Before consent is stored separately from the Reject and Accept observations.
        var beforeCookies = await cookieStore.GetAsync(scanId, cancellationToken);
        var beforeRequests = await networkStore.GetAsync(scanId, cancellationToken);
        var reject = await rejectStore.GetAsync(scanId, cancellationToken);
        var accept = await acceptStore.GetAsync(scanId, cancellationToken);

        var evidence = new Dictionary<Guid, ConsentFindingEvidenceDto>();
        var banner = await consentStore.GetAsync(scanId, cancellationToken);
        if (banner is { PassiveConsentWordingDetected: true })
        {
            evidence.Add(banner.Id, new ConsentFindingEvidenceDto
            {
                ObservationId = banner.Id,
                Kind = "ConsentBanner",
                Domain = Uri.TryCreate(banner.SourcePageUrl, UriKind.Absolute, out var url) ? url.Host : string.Empty,
                ConsentState = nameof(ConsentState.BeforeConsent),
                MatchedText = banner.PassiveConsentWordingText,
                SourcePageUrl = banner.SourcePageUrl
            });
        }

        var cookies = beforeCookies.Concat(reject?.Scenario.Cookies ?? [])
            .Concat(accept?.Scenario.Cookies ?? []);
        foreach (var cookie in cookies)
        {
            evidence.TryAdd(cookie.Id, new ConsentFindingEvidenceDto
            {
                ObservationId = cookie.Id,
                Kind = "Cookie",
                Domain = cookie.Domain,
                ConsentState = cookie.ConsentState.ToString(),
                CookieName = cookie.Name,
                CookiePath = cookie.Path,
                Secure = cookie.Secure
            });
        }

        var requests = beforeRequests.Concat(reject?.Scenario.NetworkRequests ?? [])
            .Concat(accept?.Scenario.NetworkRequests ?? []);
        foreach (var request in requests)
        {
            evidence.TryAdd(request.Id, new ConsentFindingEvidenceDto
            {
                ObservationId = request.Id,
                Kind = "NetworkRequest",
                Domain = request.Domain,
                ConsentState = request.ConsentState.ToString(),
                RequestUrl = request.RequestUrl,
                ResourceType = request.ResourceType
            });
        }

        return evidence;
    }
}
