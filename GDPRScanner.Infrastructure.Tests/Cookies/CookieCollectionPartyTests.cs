using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Application.Services.Network;

using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;

using GDPRScanner.Infrastructure.Domains;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Tests.TestSupport;

using Microsoft.Playwright;

using Moq;

namespace GDPRScanner.Infrastructure.Tests.Cookies;

public class CookieCollectionPartyTests
{
    private const string FinalUrl = "https://shop.example.co.uk/final";

    [Theory]
    [InlineData(ConsentState.BeforeConsent)]
    [InlineData(ConsentState.Rejected)]
    [InlineData(ConsentState.Accepted)]
    public async Task Collection_ClassifiesAgainstMainPageNotIframe_AndPreservesAttributes(ConsentState state)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        await using var context = await browser.NewContextAsync();
        await ConfigureRoutesAsync(context);
        var page = await context.NewPageAsync();

        // Fulfilled routes keep the test offline. The WebsiteScanner test below covers guarded redirects.
        await page.GotoAsync(FinalUrl);
        Assert.Equal(FinalUrl, page.Url);
        Assert.Contains(page.Frames, frame => frame.Url == "https://frame.other.org/");
        await context.AddCookiesAsync(
        [
            new Cookie { Name = "first", Value = "unused", Domain = ".example.co.uk", Path = "/scope",
                Secure = true, HttpOnly = true, SameSite = SameSiteAttribute.None, Expires = 1893456000 },
            new Cookie { Name = "third", Value = "unused", Domain = ".other.org", Path = "/",
                Secure = true, SameSite = SameSiteAttribute.Lax },
            new Cookie { Name = "unknown", Value = "unused", Domain = "127.0.0.1", Path = "/",
                SameSite = SameSiteAttribute.Strict }
        ]);
        var originalCookies = await context.CookiesAsync();
        var observations = await CollectAsync(page, state);

        Assert.Equal(3, observations.Count);
        Assert.Equal(CookiePartyType.FirstParty, observations.Single(cookie => cookie.Name == "first").PartyType);
        Assert.Equal(CookiePartyType.ThirdParty, observations.Single(cookie => cookie.Name == "third").PartyType);
        Assert.Equal(CookiePartyType.Unknown, observations.Single(cookie => cookie.Name == "unknown").PartyType);
        foreach (var cookie in observations)
        {
            var original = originalCookies.Single(value => value.Name == cookie.Name);
            Assert.Equal(original.Domain, cookie.Domain);
            Assert.Equal(original.Path, cookie.Path);
            Assert.Equal(original.Secure, cookie.Secure);
            Assert.Equal(original.HttpOnly, cookie.HttpOnly);
            Assert.Equal(original.SameSite.ToString(), cookie.SameSite);
            DateTime? expires = original.Expires > 0
                ? DateTimeOffset.FromUnixTimeSeconds((long)original.Expires).UtcDateTime : null;
            Assert.Equal(expires, cookie.ExpiresAtUtc);
            Assert.Equal(state, cookie.ConsentState);
        }
    }

    [Theory]
    [InlineData(ConsentState.Rejected)]
    [InlineData(ConsentState.Accepted)]
    public async Task Collection_UsesMainPageAfterConsentActionRedirect(ConsentState state)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        await using var context = await browser.NewContextAsync();
        await ConfigureRoutesAsync(context, redirectOnClick: true);
        var page = await context.NewPageAsync();
        await page.GotoAsync(FinalUrl);
        await context.AddCookiesAsync(
        [
            new Cookie { Name = "previousSite", Value = "unused", Domain = ".example.co.uk", Path = "/" },
            new Cookie { Name = "currentSite", Value = "unused", Domain = ".example.org", Path = "/" }
        ]);

        var observations = await CollectAsync(page, state);

        Assert.Equal("https://after.example.org/", page.Url);
        Assert.Equal(CookiePartyType.ThirdParty, observations.Single(cookie => cookie.Name == "previousSite").PartyType);
        Assert.Equal(CookiePartyType.FirstParty, observations.Single(cookie => cookie.Name == "currentSite").PartyType);
    }

    [Fact]
    public async Task WebsiteScanner_PassesFinalUrlAndSharedClassifierToEveryScenario()
    {
        await using var server = new PolicyTestServer();
        server.RedirectPages["/start"] = server.Origin + "/final";
        server.HtmlPages["/frame"] = "<html><body>Embedded page</body></html>";
        server.HtmlPages["/final"] = """
            <html><body>
                <script>document.cookie = 'observed=present; path=/';</script>
                <iframe src="/frame"></iframe>
                <div role="dialog">We use cookies.
                    <button>Accept all</button><button>Reject all</button>
                </div>
            </body></html>
            """;
        var classifier = new Mock<ICookiePartyClassifier>(MockBehavior.Strict);
        classifier.Setup(value => value.Classify("127.0.0.1", server.Origin + "/final"))
            .Returns(CookiePartyType.ThirdParty);
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync,
            cookiePartyClassifier: classifier.Object);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/start", timeout.Token);

        Assert.Equal(1, result.BeforeChoiceCookieSnapshotCount);
        // A distinctive mocked result proves the injected classifier reaches all three collectors.
        Assert.Equal(CookiePartyType.ThirdParty, Assert.Single(result.CookieObservations).PartyType);
        Assert.Equal(RejectScenarioStatus.Completed, result.RejectResult!.Status);
        Assert.Equal(CookiePartyType.ThirdParty, Assert.Single(result.RejectResult.Cookies).PartyType);
        Assert.Equal(AcceptScenarioStatus.Completed, result.AcceptResult!.Status);
        Assert.Equal(CookiePartyType.ThirdParty, Assert.Single(result.AcceptResult.Cookies).PartyType);
        classifier.Verify(value => value.Classify("127.0.0.1", server.Origin + "/final"), Times.Exactly(3));
        classifier.VerifyNoOtherCalls();
    }

    private static async Task<IReadOnlyCollection<CookieObservation>> CollectAsync(IPage page, ConsentState state)
    {
        var classifier = new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()));
        var consent = new ConsentScanResult
        {
            Observation = new ConsentObservation
            {
                DetectionStatus = ConsentDetectionStatus.Detected,
                RejectControlDetected = true,
                AcceptControlDetected = true
            },
            RejectSelector = "#reject",
            AcceptSelector = "#accept"
        };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        if (state == ConsentState.BeforeConsent)
            return await new BeforeConsentObserver(classifier, new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).CaptureCookiesAsync(page.Context, page.Url, timeout.Token);
        if (state == ConsentState.Rejected)
        {
            var result = await new RejectPageScanner(classifier, new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).ScanAsync(page, consent, timeout.Token);
            Assert.Equal(RejectScenarioStatus.Completed, result.Status);
            return result.Cookies;
        }
        var accepted = await new AcceptPageScanner(classifier, new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).ScanAsync(page, consent, timeout.Token);
        Assert.Equal(AcceptScenarioStatus.Completed, accepted.Status);
        return accepted.Cookies;
    }

    private static Task ConfigureRoutesAsync(IBrowserContext context, bool redirectOnClick = false) =>
        context.RouteAsync("**/*", async route =>
        {
            var click = redirectOnClick ? "onclick=\"location.href='https://after.example.org/'\"" : "";
            await route.FulfillAsync(new RouteFulfillOptions
            {
                ContentType = "text/html",
                Body = route.Request.Url == FinalUrl
                    ? $"<html><body><button id='accept' {click}>Accept all</button>"
                        + $"<button id='reject' {click}>Reject all</button>"
                        + "<iframe src='https://frame.other.org/'></iframe></body></html>"
                    : "<html><body>Loaded</body></html>"
            });
        });
}
