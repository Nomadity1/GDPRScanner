using GDPRScanner.Application.Services.Network;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;
using Xunit;

namespace GDPRScanner.Application.Tests.Network;

public sealed class NetworkRequestPurposeAssessorTests
{
    [Theory]
    [InlineData("https://region1.google-analytics.com/g/collect?private=example", "image", "analytics", true, "/g/collect")]
    [InlineData("https://analytics.google.com/g/collect", "fetch", "analytics", true, "/g/collect")]
    [InlineData("https://pagead2.googlesyndication.com/pagead/js/adsbygoogle.js", "script", "advertising", true, "/pagead/js/adsbygoogle.js")]
    [InlineData("https://cdn.example.com/fonts/main.woff2", "font", "pageResource", false, "/fonts/main.woff2")]
    [InlineData("https://cdn.example.com/assets/main.css", "stylesheet", "pageResource", false, "/assets/main.css")]
    [InlineData("https://cdn.example.com/image.png", "image", "pageResource", false, "/image.png")]
    [InlineData("https://www.google-analytics.com/analytics.js", "script", "unknown", false, "/analytics.js")]
    [InlineData("https://www.google-analytics.com.example.net/g/collect", "fetch", "unknown", false, "/g/collect")]
    [InlineData("https://pagead2.googlesyndication.com/other", "fetch", "unknown", false, "/other")]
    [InlineData("https://consent.cookiebot.com/uc.js", "script", "consentManagement", false, "/uc.js")]
    [InlineData("https://consent.cookiebot.com.example.net/uc.js", "script", "unknown", false, "/uc.js")]
    public void AssessesSpecificEndpointsBeforeUsingResourceType(
        string url, string resourceType, string expectedKind, bool reviewFirst, string expectedPath)
    {
        var request = new NetworkRequestObservation(url, new Uri(url).Host, resourceType, ConsentState.BeforeConsent);

        var assessment = NetworkRequestPurposeAssessor.Assess(request);

        Assert.Equal(expectedKind, assessment.Kind);
        var expectedReasonCode = expectedKind switch
        {
            "analytics" => "googleAnalyticsCollection",
            "advertising" => "googleAdSenseScript",
            "pageResource" => resourceType,
            "consentManagement" => "cookiebotScript",
            _ => "insufficientEvidence"
        };
        Assert.Equal(expectedReasonCode, assessment.ReasonCode);
        Assert.Equal(reviewFirst, assessment.ReviewFirst);
        Assert.Equal(expectedPath, assessment.Path);
        Assert.False(string.IsNullOrWhiteSpace(assessment.Reason));
    }
}
