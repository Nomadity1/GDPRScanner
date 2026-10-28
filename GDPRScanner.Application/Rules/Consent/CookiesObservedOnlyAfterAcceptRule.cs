using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Enums;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Rules.Consent;

// Rule CONSENT-COOKIE-002: Cookies observed only after consent acceptance

// A cookie has been observed after consent acceptance that was not observed in the BeforeConsent or Reject scenarios
// It is a signal to investigate
// Does not indicate whether the cookie requires consent
public sealed class CookiesObservedOnlyAfterAcceptRule
    : IConsentAnalysisRule
{
    public string RuleId => "CONSENT-COOKIE-002";

    public IEnumerable<Finding> Evaluate(ConsentAnalysisInput input)
    {
        // Both scenarios must have completed to support this comparison.
        if (input.AcceptComparison is null ||
            input.RejectComparison is null ||
            input.AcceptResult is null ||
            input.RejectResult is null)
        {
            return [];
        }

        var alreadyObservedKeys = input.BeforeCookies
            .Concat(input.RejectResult.Cookies)
            .Select(ConsentObservationIdentity.CookieKey)
            .ToHashSet();

        var acceptedOnly = input.AcceptResult.Cookies
            .Where(cookie =>
                cookie.Id != Guid.Empty &&
                !alreadyObservedKeys.Contains(
                    ConsentObservationIdentity.CookieKey(cookie)))
            .DistinctBy(cookie => ConsentObservationIdentity.CookieKey(cookie))
            .ToArray();

        if (acceptedOnly.Length == 0)
            return [];

        var finding = new Finding(
            RuleId,
            FindingType.Observed,
            "Cookies observed only after consent acceptance",
            $"Observed {acceptedOnly.Length} cookie(s) after Accept " +
            "that were not observed in the BeforeConsent or Reject " +
            "scenarios. This is a comparison result, not a compliance verdict.",
            acceptedOnly.Select(cookie => cookie.Id)
        );

        return [finding];
    }
}