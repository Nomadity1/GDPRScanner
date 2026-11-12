using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Infrastructure.Domains;
using GDPRScanner.Infrastructure.Tests.TestSupport;
using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Domain.Enums.Network;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Consent;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Consent;

public class ConsentPageIntegrationTests
{
    [Fact]
    public async Task ScanPageAsync_ReusesLoadedPage_AndLeavesSessionOpen()
    {
        await using var server = new PolicyTestServer();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        await using var context = await browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync(server.Origin + "/consent");
        // A reload or a replacement context would lose this in-memory marker.
        await page.EvaluateAsync("window.scanMarker = 'original-page'");
        var requestsBefore = server.ReceivedPaths.Count(path => path == "/consent");
        var detector = new ConsentScanner(NullLogger<ConsentScanner>.Instance);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await detector.ScanPageAsync(Guid.NewGuid(), page, timeout.Token);

        Assert.Equal(ConsentDetectionStatus.Detected, result.Observation.DetectionStatus);
        Assert.Equal("original-page", await page.EvaluateAsync<string>("window.scanMarker"));
        Assert.Equal(requestsBefore, server.ReceivedPaths.Count(path => path == "/consent"));
        Assert.Single(context.Pages);
        Assert.False(page.IsClosed);
        Assert.Null(await page.Locator("body").GetAttributeAsync("data-choice"));
        Assert.Equal("accept-cookies", await page.Locator(result.AcceptSelector!).GetAttributeAsync("id"));
        Assert.Equal("reject-cookies", await page.Locator(result.RejectSelector!).GetAttributeAsync("id"));

        // A later step can use the selector on this exact page and session.
        await page.Locator(result.RejectSelector!).ClickAsync();
        Assert.Equal("rejected", await page.Locator("body").GetAttributeAsync("data-choice"));
    }

    [Fact]
    public async Task WebsiteScanner_UsesBaselineAndScenarioNavigations_AndReturnsAllObservations()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/combined"] = """
            <!doctype html><html><body>
                <a href="/policy">Privacy policy</a>
                <script>document.cookie = 'beforeConsent=present; path=/';</script>
                <div role="dialog">We use cookies.
                    <button>Accept all</button><button>Reject all</button>
                </div>
            </body></html>
            """;
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync);
        var scanId = Guid.NewGuid();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await scanner.ScanAsync(scanId, server.Origin + "/combined", timeout.Token);

        // One baseline visit plus separate Reject and Accept scenario visits.
        Assert.Equal(3, server.ReceivedPaths.Count(path => path == "/combined"));
        Assert.NotNull(result.ConsentObservation);
        Assert.Equal(scanId, result.ConsentObservation.ScanId);
        Assert.Equal(ConsentDetectionStatus.Detected, result.ConsentObservation.DetectionStatus);
        Assert.True(result.ConsentObservation.AcceptControlDetected);
        Assert.True(result.ConsentObservation.RejectControlDetected);
        Assert.NotNull(result.AcceptResult);
        Assert.Equal(AcceptScenarioStatus.Completed, result.AcceptResult!.Status);
        Assert.Equal(PolicyDetectionStatus.Found, result.PrivacyPolicyObservation!.DetectionStatus);
        Assert.NotEmpty(result.CookieObservations);
        Assert.All(result.CookieObservations, observation =>
            Assert.Equal(ConsentState.BeforeConsent, observation.ConsentState));
        Assert.NotEmpty(result.NetworkRequestObservations);
        Assert.All(result.NetworkRequestObservations, observation =>
            Assert.Equal(ConsentState.BeforeConsent, observation.ConsentState));
    }

    [Fact]
    public async Task Reject_CollectsAndDistinguishesConsentPreferenceAnalyticsAndUnknownCookies()
    {
        const string site = "https://shop.example.com/";
        const string analyticsUrl = "https://www.google-analytics.com/g/collect";
        const string unknownCookie = "gdpr_scanner_fixture_unregistered_37";
        // Only Reject writes these cookies and sends the analytics request.
        const string html = $$"""
            <!doctype html><html><body>
                <div role="dialog" aria-label="Cookie consent">
                    <p>We use cookies.</p>
                    <button id="accept">Accept all</button>
                    <button id="reject">Reject all</button>
                </div>
                <script>
                    document.querySelector('#reject').addEventListener('click', () => {
                        document.cookie = 'wp_consent_marketing=deny; Path=/';
                        document.cookie = '_ga=fixture; Path=/';
                        document.cookie = '{{unknownCookie}}=fixture; Path=/';
                        fetch('{{analyticsUrl}}', { mode: 'no-cors' });
                    });
                </script>
            </body></html>
            """;

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        await using var context = await browser.NewContextAsync();
        // Serve both origins inside Chromium so no analytics data leaves the test.
        await context.RouteAsync("**/*", route => route.Request.Url switch
        {
            site => route.FulfillAsync(new() { ContentType = "text/html", Body = html }),
            analyticsUrl => route.FulfillAsync(new() { Status = 204 }),
            _ => route.AbortAsync()
        });

        var page = await context.NewPageAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await page.GotoAsync(site).WaitAsync(timeout.Token);
        Assert.Empty(await context.CookiesAsync());

        var detector = new ConsentScanner(NullLogger<ConsentScanner>.Instance);
        var consent = await detector.ScanPageAsync(Guid.NewGuid(), page, timeout.Token);
        Assert.True(consent.Observation.RejectControlDetected);

        var domains = new DomainPartyClassifier(new PublicSuffixDomainResolver());
        var rejectScanner = new RejectPageScanner(new CookiePartyClassifier(domains), new NetworkPartyClassifier(domains));
        var result = await rejectScanner.ScanAsync(page, consent, timeout.Token);

        Assert.Equal(RejectScenarioStatus.Completed, result.Status);
        Assert.Equal(RejectionMethod.DirectControl, result.RejectionMethod);
        Assert.Equal(3, result.Cookies.Count);
        Assert.All(result.Cookies, cookie =>
        {
            Assert.Equal(ConsentState.Rejected, cookie.ConsentState);
            Assert.Equal(CookiePartyType.FirstParty, cookie.PartyType);
        });
        var request = Assert.Single(result.NetworkRequests, observation => observation.RequestUrl == analyticsUrl);
        Assert.Equal(ConsentState.Rejected, request.ConsentState);
        Assert.Equal(NetworkPartyType.ThirdParty, request.PartyType);

        var assessments = CookiePurposeAssessor.Assess(result.Cookies, result.NetworkRequests, ConsentState.Rejected);
        var byName = result.Cookies.ToDictionary(cookie => cookie.Name, cookie => assessments[cookie.Id]);
        Assert.Equal("savesChoice", byName["wp_consent_marketing"].Kind);
        Assert.Equal("marketing", byName["wp_consent_marketing"].ConsentCategory);
        Assert.Equal("possibleIssue", byName["_ga"].Kind);
        Assert.Equal("analytics", byName["_ga"].Purpose);
        Assert.Equal("manualReview", byName[unknownCookie].Kind);
        Assert.Null(byName[unknownCookie].CatalogHint);
    }

    [Fact]
    public async Task WebsiteScanner_ConsentDetectionFailure_DoesNotFailWebsiteScan()
    {
        await using var server = new PolicyTestServer();
        // Trigger an actual failure in the detector while leaving the website page usable.
        var brokenPage = new Mock<IPage>();
        brokenPage.SetupGet(page => page.Url).Returns(server.Origin);
        brokenPage.Setup(page => page.Locator(It.IsAny<string>(), It.IsAny<PageLocatorOptions>()))
            .Throws(new PlaywrightException("Simulated DOM detection failure"));
        var detector = new ConsentScanner(NullLogger<ConsentScanner>.Instance);
        var failedDetector = new Mock<IConsentPageScanner>();
        failedDetector.Setup(scanner => scanner.ScanPageAsync(
                It.IsAny<Guid>(), It.IsAny<IPage>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, IPage _, CancellationToken token) =>
                detector.ScanPageAsync(id, brokenPage.Object, token));
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync,
            consentScanner: failedDetector.Object);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin, timeout.Token);

        Assert.Equal(ConsentDetectionStatus.Failed, result.ConsentObservation!.DetectionStatus);
        Assert.False(string.IsNullOrWhiteSpace(result.ConsentObservation.ErrorMessage));
        Assert.Equal(PolicyDetectionStatus.Found, result.PrivacyPolicyObservation!.DetectionStatus);
        Assert.NotEmpty(result.NetworkRequestObservations);
    }

    [Fact]
    public async Task ScanPageAsync_Cancellation_DoesNotCloseCallerPage()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync();
        var detector = new ConsentScanner(NullLogger<ConsentScanner>.Instance);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            detector.ScanPageAsync(Guid.NewGuid(), page, cancellation.Token));

        Assert.False(page.IsClosed);
    }

    [Fact]
    public async Task WebsiteScanner_MissingReject_ReturnsResultAndPreservesBeforeConsent()
    {
        await using var server = new PolicyTestServer();

        server.HtmlPages["/accept-only"] = """
        <!doctype html>
        <html>
        <body>
            <script>
                document.cookie = "beforeCookie=present; path=/";
            </script>

            <div role="dialog">
                <p>We use cookies.</p>
                <button>Accept all</button>
            </div>
        </body>
        </html>
        """;

        var scanner = new WebsiteScanner(
            new PrivacyPolicyLocator(),
            server.IsAllowedAsync);

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        var result = await scanner.ScanAsync(
            Guid.NewGuid(),
            server.Origin + "/accept-only",
            timeout.Token);

        // Consent detection succeeded even though Reject was not found.
        Assert.NotNull(result.ConsentObservation);
        Assert.Equal(
            ConsentDetectionStatus.Detected,
            result.ConsentObservation.DetectionStatus);

        Assert.True(result.ConsentObservation.AcceptControlDetected);
        Assert.False(result.ConsentObservation.RejectControlDetected);

        // Missing Reject is a scenario outcome, not an exception.
        Assert.NotNull(result.RejectResult);
        Assert.Equal(
            RejectScenarioStatus.SettingsUnsupported,
            result.RejectResult.Status);

        Assert.Empty(result.RejectResult.Cookies);
        Assert.Empty(result.RejectResult.NetworkRequests);

        // The initial measurement must remain available and unchanged.
        Assert.NotEmpty(result.CookieObservations);
        Assert.All(result.CookieObservations, cookie =>
            Assert.Equal(ConsentState.BeforeConsent, cookie.ConsentState));

        Assert.NotEmpty(result.NetworkRequestObservations);
        Assert.All(result.NetworkRequestObservations, request =>
            Assert.Equal(ConsentState.BeforeConsent, request.ConsentState));
    }

    [Fact]
    public async Task WebsiteScanner_DisabledReject_PreservesOtherResults()
    {
        await using var server = new PolicyTestServer();

        server.HtmlPages["/disabled-reject"] = """
        <!doctype html>
        <html>
        <body>
            <script>
                document.cookie = "beforeCookie=present; path=/";
            </script>

            <a href="/policy">Privacy policy</a>

            <div role="dialog">
                <p>We use cookies.</p>
                <button id="reject" disabled>Reject all</button>
            </div>
        </body>
        </html>
        """;

        var scanner = new WebsiteScanner(
            new PrivacyPolicyLocator(),
            server.IsAllowedAsync);

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        var result = await scanner.ScanAsync(
            Guid.NewGuid(),
            server.Origin + "/disabled-reject",
            timeout.Token);

        // Reject was found, but interaction could not be performed.
        Assert.NotNull(result.RejectResult);
        Assert.Equal(
            RejectScenarioStatus.InteractionFailed,
            result.RejectResult.Status);

        Assert.False(
            string.IsNullOrWhiteSpace(result.RejectResult.ErrorMessage));

        // Failed interaction must not look like a completed empty measurement.
        Assert.Empty(result.RejectResult.Cookies);
        Assert.Empty(result.RejectResult.NetworkRequests);

        // Policy and BeforeConsent observations must still be returned.
        Assert.NotNull(result.PrivacyPolicyObservation);
        Assert.Equal(
            PolicyDetectionStatus.Found,
            result.PrivacyPolicyObservation.DetectionStatus);

        Assert.NotEmpty(result.CookieObservations);
        Assert.All(result.CookieObservations, cookie =>
            Assert.Equal(ConsentState.BeforeConsent, cookie.ConsentState));

        Assert.NotEmpty(result.NetworkRequestObservations);
        Assert.All(result.NetworkRequestObservations, request =>
            Assert.Equal(ConsentState.BeforeConsent, request.ConsentState));
    }
}
