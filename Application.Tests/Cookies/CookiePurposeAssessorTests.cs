using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;
using Xunit;

namespace GDPRScanner.Application.Tests.Cookies;

public sealed class CookiePurposeAssessorTests
{
    [Theory]
    [InlineData("wp_consent_functional", "functional")]
    [InlineData("wp_consent_preferences", "preferences")]
    [InlineData("wp_consent_statistics", "statistics")]
    [InlineData("wp_consent_statistics-anonymous", "statistics-anonymous")]
    [InlineData("wp_consent_marketing", "marketing")]
    [InlineData("cmplz_statistics", null)]
    [InlineData("cmplz_marketing", null)]
    [InlineData("OptanonConsent", null)]
    [InlineData("OptanonAlertBoxClosed", null)]
    public void RecognizesDocumentedConsentCookies(string name, string? category)
    {
        var cookie = Cookie(name, ConsentState.Rejected);

        var assessment = CookiePurposeAssessor.Assess([cookie], [], ConsentState.Rejected)[cookie.Id];

        Assert.Equal("consentManagement", assessment.Purpose);
        Assert.Equal("savesChoice", assessment.Kind);
        Assert.Equal(category, assessment.ConsentCategory);
        Assert.Equal(category is null ? "consentPatternAfterChoice" : "wordpressChoice", assessment.ReasonCode);
    }

    [Theory]
    [InlineData("_ga", ConsentState.BeforeConsent, "possibleIssue")]
    [InlineData("_ga", ConsentState.Rejected, "possibleIssue")]
    [InlineData("_ga", ConsentState.Accepted, "observed")]
    [InlineData("_ga_Q6R3869GEQ", ConsentState.Rejected, "possibleIssue")]
    public void AssessesAnalyticsBasedOnTheMeasurement(string name, ConsentState scenario, string expectedKind)
    {
        var cookie = Cookie(name, scenario);
        var request = Request("https://www.google-analytics.com/g/collect?v=2", scenario);

        var assessment = CookiePurposeAssessor.Assess([cookie], [request], scenario)[cookie.Id];

        Assert.Equal("analytics", assessment.Purpose);
        Assert.Equal(expectedKind, assessment.Kind);
        Assert.Equal(expectedKind == "observed" ? "analyticsObserved" : "analyticsWithoutConsent", assessment.ReasonCode);
    }

    [Theory]
    [InlineData("https://www.google-analytics.com/g/collect", ConsentState.Accepted)]
    [InlineData("https://google-analytics.com.example.net/g/collect", ConsentState.Rejected)]
    [InlineData("https://www.google-analytics.com/analytics.js", ConsentState.Rejected)]
    public void RequiresAnalyticsCollectionEvidenceInTheSameMeasurement(string url, ConsentState requestScenario)
    {
        var cookie = Cookie("_ga", ConsentState.Rejected);
        var assessment = CookiePurposeAssessor.Assess(
            [cookie], [Request(url, requestScenario)], ConsentState.Rejected)[cookie.Id];

        Assert.Equal("manualReview", assessment.Kind);
    }

    [Theory]
    [InlineData("wp_consent_marketing_backup", CookiePartyType.FirstParty)]
    [InlineData("wp_consent_statistics", CookiePartyType.ThirdParty)]
    [InlineData("OptanonConsent", CookiePartyType.Unknown)]
    public void LeavesLookalikeNamesAndUnconfirmedPartyTypesForReview(string name, CookiePartyType party)
    {
        var cookie = Cookie(name, ConsentState.Rejected, party);
        var assessment = CookiePurposeAssessor.Assess([cookie], [], ConsentState.Rejected)[cookie.Id];

        Assert.Equal("manualReview", assessment.Kind);
    }

    [Fact]
    public void RequiresCookiebotEvidenceForGenericConsentName()
    {
        var cookie = Cookie("CookieConsent", ConsentState.Rejected);
        var request = Request("https://consent.cookiebot.com/uc.js", ConsentState.Rejected);

        Assert.Equal("manualReview", CookiePurposeAssessor.Assess([cookie], [], ConsentState.Rejected)[cookie.Id].Kind);
        Assert.Equal("savesChoice", CookiePurposeAssessor.Assess([cookie], [request], ConsentState.Rejected)[cookie.Id].Kind);
    }

    [Theory]
    [InlineData("IDE", ".doubleclick.net", CookiePartyType.ThirdParty, "Marketing", true)]
    [InlineData("CookieConsent", "example.com", CookiePartyType.FirstParty, "Functional", false)]
    [InlineData("_ga_Q6R3869GEQ", "example.com", CookiePartyType.FirstParty, "Analytics", false)]
    public void AddsRegistryEvidenceWithoutEscalatingTheFinding(
        string name, string domain, CookiePartyType party, string category, bool domainMatched)
    {
        var cookie = new CookieObservation(name, domain, "/", true, false, null, null, ConsentState.Rejected, party);
        var assessment = CookiePurposeAssessor.Assess([cookie], [], ConsentState.Rejected)[cookie.Id];

        Assert.Equal("manualReview", assessment.Kind);
        Assert.NotNull(assessment.CatalogHint);
        Assert.Equal(category, assessment.CatalogHint.Category);
        Assert.Equal(domainMatched, assessment.CatalogHint.DomainMatched);
        Assert.Contains("github.com/jkwakman/Open-Cookie-Database/tree/", assessment.CatalogHint.SourceUrl);
    }

    [Fact]
    public void RejectsLookalikeDomainsAndKeepsStrongRulesAheadOfTheRegistry()
    {
        var lookalike = new CookieObservation("IDE", "doubleclick.net.example.com", "/", true, false, null, null,
            ConsentState.Rejected, CookiePartyType.ThirdParty);
        var analytics = Cookie("_ga", ConsentState.Rejected);
        var request = Request("https://www.google-analytics.com/g/collect", ConsentState.Rejected);

        var results = CookiePurposeAssessor.Assess([lookalike, analytics], [request], ConsentState.Rejected);

        Assert.Null(results[lookalike.Id].CatalogHint);
        Assert.Equal("possibleIssue", results[analytics.Id].Kind);
        Assert.Null(results[analytics.Id].CatalogHint);
    }

    [Theory]
    [InlineData("ss_performanceCookiesAllowed", ConsentState.Rejected)]
    [InlineData("ss_marketingCookiesAllowed", ConsentState.Accepted)]
    public void UsesSquarespaceResourcesFromTheBaselineToConfirmConsentPreferences(string name, ConsentState scenario)
    {
        var cookie = Cookie(name, scenario);
        var baseline = Request("https://images.squarespace-cdn.com/site/asset.png", ConsentState.BeforeConsent);

        var unconfirmed = CookiePurposeAssessor.Assess([cookie], [], scenario)[cookie.Id];
        var confirmed = CookiePurposeAssessor.Assess([cookie], [], scenario, [baseline])[cookie.Id];

        Assert.Equal("consentManagement", unconfirmed.Purpose);
        Assert.Equal("manualReview", unconfirmed.Kind);
        Assert.Equal("savesChoice", confirmed.Kind);
        Assert.Contains("support.squarespace.com", confirmed.SourceUrl);
    }

    [Theory]
    [InlineData("https://assets.squarespace.com/site.js", ConsentState.BeforeConsent, "security")]
    [InlineData("https://assets.squarespace.com.example.org/site.js", ConsentState.BeforeConsent, "unknown")]
    [InlineData("https://assets.squarespace.com/site.js", ConsentState.Accepted, "unknown")]
    public void RequiresMatchingPlatformEvidenceForCrumb(string url, ConsentState requestScenario, string purpose)
    {
        var cookie = Cookie("crumb", ConsentState.Rejected);
        var assessment = CookiePurposeAssessor.Assess(
            [cookie], [], ConsentState.Rejected, [Request(url, requestScenario)])[cookie.Id];

        Assert.Equal(purpose, assessment.Purpose);
        Assert.Equal("manualReview", assessment.Kind);
    }

    [Theory]
    [InlineData(".www.google.com", "/recaptcha", "security")]
    [InlineData("www.recaptcha.net", "/recaptcha/", "security")]
    [InlineData("www.google.com.example.org", "/recaptcha", "unknown")]
    [InlineData("www.google.com", "/recaptcha-copy", "unknown")]
    public void UsesRecaptchaDomainAndPathToIdentifyLikelyBotProtection(string domain, string path, string purpose)
    {
        var cookie = new CookieObservation("_GRECAPTCHA", domain, path, true, true, "None", null,
            ConsentState.Rejected, CookiePartyType.ThirdParty);
        var assessment = CookiePurposeAssessor.Assess([cookie], [], ConsentState.Rejected)[cookie.Id];

        Assert.Equal(purpose, assessment.Purpose);
        Assert.Equal("manualReview", assessment.Kind);
        if (purpose == "security")
            Assert.Contains("developers.google.com/recaptcha", assessment.SourceUrl);
    }

    [Fact]
    public void ExplainsRegistryMatchAsEvidenceOfAPossiblePurpose()
    {
        var cookie = new CookieObservation("IDE", ".doubleclick.net", "/", true, false, null, null,
            ConsentState.Rejected, CookiePartyType.ThirdParty);
        var assessment = CookiePurposeAssessor.Assess([cookie], [], ConsentState.Rejected)[cookie.Id];

        Assert.NotNull(assessment.CatalogHint);
        Assert.StartsWith("The registry suggests a purpose.", assessment.Reason);
        Assert.Equal("registryHint", assessment.ReasonCode);
    }

    private static CookieObservation Cookie(string name, ConsentState state, CookiePartyType party = CookiePartyType.FirstParty) =>
        new(name, "example.com", "/", true, false, "Lax", null, state, party);

    private static NetworkRequestObservation Request(string url, ConsentState state) =>
        new(url, new Uri(url).Host, "script", state);
}
