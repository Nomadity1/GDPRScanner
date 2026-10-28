using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Enums;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Rules.Consent;


// Rule CONSENT-REQUEST-001: Requests remaining after consent rejection

// A network request has been observed both before and after consent rejection
// It is a signal to investigate
// Does not indicate whether the request requires consent
public sealed class RequestsRemainingAfterRejectRule
    : IConsentAnalysisRule
{
    public string RuleId => "CONSENT-REQUEST-001";

    public IEnumerable<Finding> Evaluate(ConsentAnalysisInput input)
    {
        var comparison = input.RejectComparison;

        if (comparison is null)
            return [];

        var requests = comparison.RemainingRequests
            .Where(request => request.Id != Guid.Empty)
            .DistinctBy(request => request.Id)
            .ToArray();

        if (requests.Length == 0)
            return [];

        var finding = new Finding(
            RuleId,
            FindingType.PotentialIssue,
            "Network requests remain after consent rejection",
            $"Observed {requests.Length} network request(s) both before " +
            "consent and after the Reject scenario. Review the destination, " +
            "resource type and purpose of these requests.",
            requests.Select(request => request.Id)
        );

        return [finding];
    }
}