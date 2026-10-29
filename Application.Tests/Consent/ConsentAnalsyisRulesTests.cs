
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Rules.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Findings;
using Xunit;

namespace GDPRScanner.Application.Tests.Rules.Consent;

public sealed class ConsentAnalysisRulesTests
{
    private static CookieObservation CreateCookie(
        string name = "analytics",
        string domain = "example.com",
        string path = "/",
        ConsentState state = ConsentState.Accepted)
    {
        return new CookieObservation(
            name,
            domain,
            path,
            secure: true,
            httpOnly: false,
            sameSite: null,
            expiresAtUtc: null,
            consentState: state);
    }

    private static NetworkRequestObservation CreateRequest(
        string url = "https://analytics.example.com/collect",
        string resourceType = "xhr",
        ConsentState state = ConsentState.Accepted)
    {
        return new NetworkRequestObservation(
            url,
            new Uri(url).Host,
            resourceType,
            state);
    }

    // Helper classes/methods 
    private static ScanAnalysisContext CreateScanAnalysisContext()
    {
        return new ScanAnalysisContext
        {
            ScanId = Guid.NewGuid()
        };
    }
    private static ConsentAnalysisInput CreateInput(
        IReadOnlyCollection<CookieObservation>? beforeCookies = null,
        IReadOnlyCollection<NetworkRequestObservation>? beforeRequests = null,
        RejectScanResult? rejectResult = null,
        AcceptScanResult? acceptResult = null,
        RejectComparisonResult? rejectComparison = null,
        AcceptComparisonResult? acceptComparison = null)
    {
        return new ConsentAnalysisInput
        {
            Context = CreateScanAnalysisContext(),
            BeforeCookies = beforeCookies ?? Array.Empty<CookieObservation>(),
            BeforeRequests = beforeRequests ?? Array.Empty<NetworkRequestObservation>(),
            RejectResult = rejectResult,
            AcceptResult = acceptResult,
            RejectComparison = rejectComparison,
            AcceptComparison = acceptComparison
        };
    }

    // Tests if cookie(s) exists in AddedCookies and returns finding type Observed
    [Fact]
    public void CookiesAddedAfterAcceptBaselineRule_ReturnsObservedFinding()
    {
        // Arrange
        var cookie = CreateCookie();

        var input = CreateInput(
            acceptComparison: new AcceptComparisonResult
            {
                AddedCookies = new[] { cookie }
            });

        var rule = new CookiesAddedAfterAcceptBaselineRule();

        // Act
        var findings = rule.Evaluate(input).ToArray();

        // Assert
        var finding = Assert.Single(findings);
        Assert.Equal("CONSENT-COOKIE-000", finding.RuleId);
        Assert.Equal(FindingType.Observed, finding.Type);
        Assert.Contains(cookie.Id, finding.SupportingObservationIds);
    }

    // Tests if request(s) exists in AddedRequests and returns finding type Observed
    [Fact]
    public void RequestsAddedAfterAcceptBaselineRule_ReturnsObservedFinding()
    {
        // Arrange
        var request = CreateRequest();

        var input = CreateInput(
            acceptComparison: new AcceptComparisonResult
            {
                AddedRequests = new[] { request }
            });

        var rule = new RequestsAddedAfterAcceptBaselineRule();

        // Act
        var findings = rule.Evaluate(input).ToArray();

        // Assert
        var finding = Assert.Single(findings);
        Assert.Equal("CONSENT-REQUEST-003", finding.RuleId);
        Assert.Equal(FindingType.Observed, finding.Type);
        Assert.Contains(request.Id, finding.SupportingObservationIds);
    }

    // Tests if cookie(s) exists after Accept but not before Consent or after Reject, and returns finding type Observed
    [Fact]
    public void CookiesObservedOnlyAfterAcceptRule_ReturnsObservedFinding()
    {
        // Arrange
        var acceptedCookie = CreateCookie();

        var input = CreateInput(
            acceptComparison: new AcceptComparisonResult(),
            rejectComparison: new RejectComparisonResult(),
            beforeCookies: Array.Empty<CookieObservation>(),
            acceptResult: new AcceptScanResult
            {
                Status = AcceptScenarioStatus.Completed,
                Cookies = new[] { acceptedCookie }
            },
            rejectResult: new RejectScanResult
            {
                Status = RejectScenarioStatus.Completed,
                Cookies = Array.Empty<CookieObservation>()
            });

        var rule = new CookiesObservedOnlyAfterAcceptRule();

        // Act
        var findings = rule.Evaluate(input).ToArray();

        // Assert
        var finding = Assert.Single(findings);
        Assert.Equal("CONSENT-COOKIE-002", finding.RuleId);
        Assert.Equal(FindingType.Observed, finding.Type);
        Assert.Contains(acceptedCookie.Id, finding.SupportingObservationIds);
    }

    // Tests if cookie(s) exists in RemainingCookies after Reject, and returns finding type PotentialIssue
    [Fact]
    public void CookiesRemainingAfterRejectRule_ReturnsPotentialIssue()
    {
        // Arrange
        var cookie = CreateCookie(state: ConsentState.Rejected);

        var input = CreateInput(
            rejectComparison: new RejectComparisonResult
            {
                RemainingCookies = new[] { cookie }
            });

        var rule = new CookiesRemainingAfterRejectRule();

        // Act
        var findings = rule.Evaluate(input).ToArray();

        // Assert
        var finding = Assert.Single(findings);
        Assert.Equal("CONSENT-COOKIE-001", finding.RuleId);
        Assert.Equal(FindingType.PotentialIssue, finding.Type);
        Assert.Contains(cookie.Id, finding.SupportingObservationIds);
    }

    // Tests if request(s) exists after Accept but not before Consent or after Reject, and returns finding type Observed
    [Fact]
    public void RequestsObservedOnlyAfterAcceptRule_ReturnsObservedFinding()
    {
        // Arrange
        var acceptedRequest = CreateRequest();

        var input = CreateInput(
            acceptComparison: new AcceptComparisonResult(),
            rejectComparison: new RejectComparisonResult(),
            beforeRequests: Array.Empty<NetworkRequestObservation>(),
            acceptResult: new AcceptScanResult
            {
                Status = AcceptScenarioStatus.Completed,
                NetworkRequests = new[] { acceptedRequest }
            },
            rejectResult: new RejectScanResult
            {
                Status = RejectScenarioStatus.Completed,
                NetworkRequests = Array.Empty<NetworkRequestObservation>()
            });

        var rule = new RequestsObservedOnlyAfterAcceptRule();

        // Act
        var findings = rule.Evaluate(input).ToArray();

        // Assert
        var finding = Assert.Single(findings);
        Assert.Equal("CONSENT-REQUEST-002", finding.RuleId);
        Assert.Equal(FindingType.Observed, finding.Type);
        Assert.Contains(acceptedRequest.Id, finding.SupportingObservationIds);
    }

    // Tests if request(s) exists in RemainingRequests after Reject, and returns finding type PotentialIssue
    [Fact]
    public void RequestsRemainingAfterRejectRule_ReturnsPotentialIssue()
    {
        // Arrange
        var request = CreateRequest(state: ConsentState.Rejected);

        var input = CreateInput(
            rejectComparison: new RejectComparisonResult
            {
                RemainingRequests = new[] { request }
            });

        var rule = new RequestsRemainingAfterRejectRule();

        // Act
        var findings = rule.Evaluate(input).ToArray();

        // Assert
        var finding = Assert.Single(findings);
        Assert.Equal("CONSENT-REQUEST-001", finding.RuleId);
        Assert.Equal(FindingType.PotentialIssue, finding.Type);
        Assert.Contains(request.Id, finding.SupportingObservationIds);
    }

    // Tests that no findings are returned when RejectComparison exists for CookiesAddedAfterAcceptBaselineRule
    [Fact]
    public void CookiesAddedAfterAcceptBaselineRule_ReturnsNoFindingWhenRejectComparisonExists()
    {
        var cookie = CreateCookie();

        var input = CreateInput(
            acceptComparison: new AcceptComparisonResult
            {
                AddedCookies = new[] { cookie }
            },
            rejectComparison: new RejectComparisonResult());

        var rule = new CookiesAddedAfterAcceptBaselineRule();

        var findings = rule.Evaluate(input).ToArray();

        Assert.Empty(findings);
    }
    // Tests that cookies are not reported as findings if they were already observed after Reject, even if they are also observed after Accept
    [Fact]
    public void CookiesObservedOnlyAfterAcceptRule_ReturnsNoFindingWhenCookieWasAlreadyObservedAfterReject()
    {
        var beforeCookie = CreateCookie(state: ConsentState.BeforeConsent);

        // Ny observation med samma identitet, men annat observations-ID.
        var rejectedCookie = CreateCookie(state: ConsentState.Rejected);

        var acceptedCookie = CreateCookie(state: ConsentState.Accepted);

        var input = CreateInput(
            acceptComparison: new AcceptComparisonResult(),
            rejectComparison: new RejectComparisonResult(),
            beforeCookies: new[] { beforeCookie },
            acceptResult: new AcceptScanResult
            {
                Status = AcceptScenarioStatus.Completed,
                Cookies = new[] { acceptedCookie }
            },
            rejectResult: new RejectScanResult
            {
                Status = RejectScenarioStatus.Completed,
                Cookies = new[] { rejectedCookie }
            });

        var rule = new CookiesObservedOnlyAfterAcceptRule();

        var findings = rule.Evaluate(input).ToArray();

        Assert.Empty(findings);
    }

    // Tests that no findings are returned when RejectComparison is missing for RequestsRemainingAfterRejectRule
    [Fact]
    public void RequestsRemainingAfterRejectRule_ReturnsNoFindingWhenComparisonIsMissing()
    {
        var input = CreateInput(rejectComparison: null);

        var rule = new RequestsRemainingAfterRejectRule();

        var findings = rule.Evaluate(input).ToArray();

        Assert.Empty(findings);
    }
}