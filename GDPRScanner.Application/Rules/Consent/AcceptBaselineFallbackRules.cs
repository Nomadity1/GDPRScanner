using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Rules.Consent;

// Rule CONSENT-COOKIE-000: Cookies observed before and after Accept (baseline)

// Fallback findings that compare Accept with BeforeConsent 
// They do not claim whether an observation requires consent
// They do not claim anything about Reject


public sealed class CookiesAddedAfterAcceptBaselineRule : IConsentAnalysisRule
{
    public string RuleId => "CONSENT-COOKIE-000";

    public IEnumerable<Finding> Evaluate(ConsentAnalysisInput input)
    {
        if (input.AcceptComparison is null || input.RejectComparison is not null)
            return [];

        var cookies = input.AcceptComparison.AddedCookies
            .Where(cookie => cookie.Id != Guid.Empty)
            .DistinctBy(ConsentObservationIdentity.CookieKey)
            .ToArray();

        if (cookies.Length == 0)
            return [];

        return [new Finding(
            RuleId,
            FindingType.Observed,
            "Cookies observed after Accept but not in the baseline",
            $"Observed {cookies.Length} cookie(s) after Accept that were not " +
            "observed before consent. A Reject comparison was unavailable; " +
            "this observation is not a compliance verdict.",
            cookies.Select(cookie => cookie.Id))];
    }
}

// NETWORK REQUESTS 
public sealed class RequestsAddedAfterAcceptBaselineRule : IConsentAnalysisRule
{
    public string RuleId => "CONSENT-REQUEST-003";

    public IEnumerable<Finding> Evaluate(ConsentAnalysisInput input)
    {
        if (input.AcceptComparison is null || input.RejectComparison is not null)
            return [];

        var requests = input.AcceptComparison.AddedRequests
            .Where(request => request.Id != Guid.Empty)
            .DistinctBy(ConsentObservationIdentity.RequestKey)
            .ToArray();

        if (requests.Length == 0)
            return [];

        return [new Finding(
            RuleId,
            FindingType.Observed,
            "Network requests observed after Accept but not in the baseline",
            $"Observed {requests.Length} network request(s) during or after Accept " +
            "that were not observed before consent. A Reject comparison was " +
            "unavailable; differences between observation windows do not prove " +
            "that requests were blocked or establish compliance.",
            requests.Select(request => request.Id))];
    }
}
