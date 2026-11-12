using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Rules.Consent;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Findings;
using Xunit;

namespace GDPRScanner.Application.Tests.Rules.Consent;

public sealed class CookiesWithoutSecureRuleTests
{
    [Fact]
    public void HttpsPage_ReportsOnlyCookiesWithoutSecureAndLinksToTheObservation()
    {
        var cookie = CreateCookie(secure: false);
        var context = new ScanAnalysisContext();
        var input = new ConsentAnalysisInput
        {
            Context = context,
            BeforePageUrl = "https://example.com/",
            BeforeCookies = [cookie, CreateCookie(secure: true)],
            BeforeRequests = []
        };

        var analyzer = new ConsentAnalyzer([new CookiesWithoutSecureRule()]);

        var finding = Assert.Single(analyzer.Analyze(input));
        Assert.Equal(FindingType.PotentialIssue, finding.Type);
        Assert.Equal(cookie.Id, Assert.Single(finding.SupportingObservationIds));
        Assert.Contains(cookie.Name, finding.Description);
        Assert.Same(finding, Assert.Single(context.Findings));
    }

    [Theory]
    [InlineData("http://example.com/")]
    [InlineData("invalid-url")]
    [InlineData(null)]
    public void WithoutVerifiedHttpsPage_DoesNotReportFinding(string? pageUrl)
    {
        var input = new ConsentAnalysisInput
        {
            Context = new ScanAnalysisContext(),
            BeforePageUrl = pageUrl,
            BeforeCookies = [CreateCookie(secure: false)],
            BeforeRequests = []
        };

        Assert.Empty(new CookiesWithoutSecureRule().Evaluate(input));
    }

    private static CookieObservation CreateCookie(bool secure) =>
        new("session", "example.com", "/", secure, httpOnly: true, sameSite: "Lax",
            expiresAtUtc: null, consentState: ConsentState.BeforeConsent);
}
