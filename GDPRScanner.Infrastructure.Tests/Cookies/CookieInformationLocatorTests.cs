using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Infrastructure.Scanning.Cookies;

namespace GDPRScanner.Infrastructure.Tests.Cookies;

public sealed class CookieInformationLocatorTests
{
    private const string Source = "https://example.com/site/start";
    private readonly CookieInformationLocator _locator = new();

    [Theory]
    [InlineData("Cookie Policy", "../legal/cookie-policy", "https://example.com/legal/cookie-policy")]
    [InlineData("Cookies", "/cookies", "https://example.com/cookies")]
    [InlineData("Cookie Settings", "/preferences", "https://example.com/preferences")]
    [InlineData("Cookies & Privacy", "/privacy#cookies", "https://example.com/privacy#cookies")]
    [InlineData("Så här använder vi kakor", "/information", "https://example.com/information")]
    [InlineData("Så här använder Försäkringskassan kakor", "/information", "https://example.com/information")]
    [InlineData("Cookieinställningar", "/val", "https://example.com/val")]
    [InlineData("Read more", "/cookie-policy", "https://example.com/cookie-policy")]
    public void FindsCookieInformationAndResolvesTheUrl(string text, string href, string expected)
    {
        var observation = _locator.Locate(Source, [Link(text, href)]);

        Assert.Equal(CookieInformationDetectionStatus.Found, observation.DetectionStatus);
        Assert.Equal(expected, observation.InformationUrl);
        Assert.Equal(text, observation.MatchedLinkText);
        Assert.Equal(Source, observation.SourcePageUrl);
    }

    [Theory]
    [InlineData("Read more", "/information")]
    [InlineData("Privacy policy", "/privacy")]
    [InlineData("Cookie recipes", "/cookie-recipes")]
    [InlineData("Cookie settings", "#")]
    [InlineData("Cookie settings", "javascript:void(0)")]
    [InlineData("Cookie settings", Source)]
    public void IgnoresAmbiguousLinksAndDialogControls(string text, string href)
    {
        var observation = _locator.Locate(Source, [Link(text, href)]);

        Assert.Equal(CookieInformationDetectionStatus.NotDetected, observation.DetectionStatus);
        Assert.Null(observation.InformationUrl);
    }

    [Fact]
    public void ReturnsNotDetectedWhenThePageHasNoLinks()
    {
        Assert.Equal(CookieInformationDetectionStatus.NotDetected,
            _locator.Locate(Source, []).DetectionStatus);
    }

    [Fact]
    public void PrefersTheCookiePolicyOverSettings()
    {
        var observation = _locator.Locate(Source,
            [Link("Cookie settings", "/preferences"), Link("Cookie policy", "/cookie-policy")]);

        Assert.Equal("https://example.com/cookie-policy", observation.InformationUrl);
    }

    private static PrivacyPolicyLinkCandidate Link(string text, string href) =>
        new() { LinkText = text, Href = href };
}
