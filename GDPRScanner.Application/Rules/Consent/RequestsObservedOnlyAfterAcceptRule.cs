using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Enums;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Rules.Consent;

// Rule CONSENT-REQUEST-002: Network requests observed only after consent acceptance

// A network request has been observed after consent acceptance that was not observed in the BeforeConsent or Reject scenarios
// It is a signal to investigate
// Does not indicate whether the request requires consent
public sealed class RequestsObservedOnlyAfterAcceptRule
    : IConsentAnalysisRule
{
    public string RuleId => "CONSENT-REQUEST-002";

    public IEnumerable<Finding> Evaluate(ConsentAnalysisInput input)
    {
        if (input.AcceptComparison is null ||
            input.RejectComparison is null ||
            input.AcceptResult is null ||
            input.RejectResult is null)
        {
            return [];
        }

        var alreadyObservedKeys = input.BeforeRequests
            .Concat(input.RejectResult.NetworkRequests)
            .Select(ConsentObservationIdentity.RequestKey)
            .ToHashSet();

        var acceptedOnly = input.AcceptResult.NetworkRequests
            .Where(request =>
                request.Id != Guid.Empty &&
                !alreadyObservedKeys.Contains(
                    ConsentObservationIdentity.RequestKey(request)))
            .DistinctBy(request =>
                ConsentObservationIdentity.RequestKey(request))
            .ToArray();

        if (acceptedOnly.Length == 0)
            return [];

        var finding = new Finding(
            RuleId,
            FindingType.Observed,
            "Network requests observed only after consent acceptance",
            $"Observed {acceptedOnly.Length} network request(s) after " +
            "Accept that were not observed in the BeforeConsent or Reject " +
            "scenarios. Review the destinations and purposes of these requests.",
            acceptedOnly.Select(request => request.Id)
        );

        return [finding];
    }
}