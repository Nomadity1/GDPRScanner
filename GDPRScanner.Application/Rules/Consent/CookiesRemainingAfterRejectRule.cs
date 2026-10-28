using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Enums;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Rules.Consent;


// Rule CONSENT-COOKIE-001: Cookies remaining after cookies are rejected

// A cookie has been observed both before and after consent rejection
// It is a signal to investigate
// Does not indicate whether the cookie requires consent
public sealed class CookiesRemainingAfterRejectRule
    : IConsentAnalysisRule
{
    public string RuleId => "CONSENT-COOKIE-001";

    public IEnumerable<Finding> Evaluate(ConsentAnalysisInput input)
    {
        var comparison = input.RejectComparison;

        // A completed comparison is required
        if (comparison is null)
            return [];

        var cookies = comparison.RemainingCookies
            .Where(cookie => cookie.Id != Guid.Empty)
            .DistinctBy(cookie => cookie.Id)
            .ToArray();

        if (cookies.Length == 0)
            return [];

        var finding = new Finding(
            RuleId,
            FindingType.PotentialIssue,
            "Cookies remain after consent rejection",
            $"Observed {cookies.Length} cookie(s) both before consent " +
            "and after the Reject scenario. Review their purpose and " +
            "whether they require consent.",
            cookies.Select(cookie => cookie.Id)
        );

        return [finding];
    }
}