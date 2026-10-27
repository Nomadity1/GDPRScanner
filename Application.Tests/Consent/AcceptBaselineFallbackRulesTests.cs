using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Rules.Consent;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Findings;
using Xunit;

namespace GDPRScanner.Application.Tests.Consent;

public class AcceptBaselineFallbackRulesTests
{
    private static readonly IConsentAnalysisRule[] Rules =
    [new CookiesAddedAfterAcceptBaselineRule(), new RequestsAddedAfterAcceptBaselineRule()];

    [Fact]
    public void Analyze_WhenRejectUnavailable_ReportsAddedObservationsWithEvidence()
    {
        var baselineCookie = Cookie("existing", ConsentState.BeforeConsent);
        var addedCookie = Cookie("new", ConsentState.Accepted);
        var duplicateCookie = Cookie("new", ConsentState.Accepted);
        var baselineRequest = Request("https://example.com/before", ConsentState.BeforeConsent);
        var addedRequest = Request("https://example.com/after", ConsentState.Accepted);
        var accept = new AcceptScanResult
        {
            Status = AcceptScenarioStatus.Completed,
            Cookies = [Cookie("existing", ConsentState.Accepted), addedCookie, duplicateCookie],
            NetworkRequests = [addedRequest]
        };
        var comparison = new AcceptComparisonService().Compare(
            [baselineCookie], [baselineRequest], accept);
        var input = Input(comparison);

        var findings = new ConsentAnalyzer(Rules).Analyze(input);

        Assert.Equal(2, findings.Count);
        var cookieFinding = Assert.Single(findings, finding => finding.RuleId == "CONSENT-COOKIE-003");
        Assert.Equal(FindingType.Observed, cookieFinding.Type);
        Assert.Equal(addedCookie.Id, Assert.Single(cookieFinding.SupportingObservationIds));
        var requestFinding = Assert.Single(findings, finding => finding.RuleId == "CONSENT-REQUEST-003");
        Assert.Equal(FindingType.Observed, requestFinding.Type);
        Assert.Equal(addedRequest.Id, Assert.Single(requestFinding.SupportingObservationIds));
        Assert.Equal(2, input.Context.Findings.Count);
    }

    [Fact]
    public void Analyze_WhenRejectComparisonExists_DoesNotEmitFallbackFindings()
    {
        var input = Input(new AcceptComparisonResult
        {
            AddedCookies = [Cookie("new", ConsentState.Accepted)],
            AddedRequests = [Request("https://example.com/new", ConsentState.Accepted)]
        }, new RejectComparisonResult());

        Assert.Empty(new ConsentAnalyzer(Rules).Analyze(input));
        Assert.Empty(input.Context.Findings);
    }

    [Fact]
    public void Analyze_WhenAcceptComparisonIsUnavailable_DoesNotEmitFindings()
    {
        var input = Input(null);

        Assert.Empty(new ConsentAnalyzer(Rules).Analyze(input));
    }

    [Fact]
    public void Analyze_WhenNoObservationsWereAdded_DoesNotEmitFindings()
    {
        var input = Input(new AcceptComparisonResult());

        Assert.Empty(new ConsentAnalyzer(Rules).Analyze(input));
    }

    private static ConsentAnalysisInput Input(
        AcceptComparisonResult? acceptComparison,
        RejectComparisonResult? rejectComparison = null) => new()
    {
        Context = new ScanAnalysisContext(),
        BeforeCookies = Array.Empty<CookieObservation>(),
        BeforeRequests = Array.Empty<NetworkRequestObservation>(),
        AcceptComparison = acceptComparison,
        RejectComparison = rejectComparison
    };

    private static CookieObservation Cookie(string name, ConsentState state) =>
        new(name, "example.com", "/", true, false, "Lax", null, state);

    private static NetworkRequestObservation Request(string url, ConsentState state) =>
        new(url, "example.com", "script", state);
}
