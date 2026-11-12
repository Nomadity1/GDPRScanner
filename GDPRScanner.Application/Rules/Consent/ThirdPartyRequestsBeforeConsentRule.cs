using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Enums.Network;

namespace GDPRScanner.Application.Rules.Consent;

public sealed class ThirdPartyRequestsBeforeConsentRule : IConsentAnalysisRule
{
    public string RuleId => "CONSENT-REQUEST-004";

    public IEnumerable<Finding> Evaluate(ConsentAnalysisInput input)
    {
        // Reuse the scanner's party classification. It describes the destination, not the request's purpose.
        var requests = input.BeforeRequests
            .Where(request => request.PartyType == NetworkPartyType.ThirdParty)
            .ToArray();

        if (requests.Length == 0)
            yield break;

        // Keep one finding while retaining the evidence for every matching request observation.
        var domainCount = requests
            .Select(request => request.Domain)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        var domainLabel = domainCount == 1 ? "domain" : "domains";

        yield return new Finding(
            RuleId,
            FindingType.ManualReviewRequired,
            "Third-party requests observed before consent",
            $"The browser contacted {domainCount} external {domainLabel} before a consent choice was made. " +
            "Review what these requests are used for and whether they need to wait for consent.",
            requests.Select(request => request.Id));
    }
}
