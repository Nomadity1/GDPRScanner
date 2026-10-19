using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;
using GDPRScanner.Domain.Enums;
using GDPRScanner.Infrastructure.Scanning;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests;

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
    public async Task WebsiteScanner_UsesOneNavigation_AndReturnsAllObservations()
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

        Assert.Equal(1, server.ReceivedPaths.Count(path => path == "/combined"));
        Assert.NotNull(result.ConsentObservation);
        Assert.Equal(scanId, result.ConsentObservation.ScanId);
        Assert.Equal(ConsentDetectionStatus.Detected, result.ConsentObservation.DetectionStatus);
        Assert.True(result.ConsentObservation.AcceptControlDetected);
        Assert.True(result.ConsentObservation.RejectControlDetected);
        Assert.Equal(PolicyDetectionStatus.Found, result.PrivacyPolicyObservation!.DetectionStatus);
        Assert.NotEmpty(result.CookieObservations);
        Assert.All(result.CookieObservations, observation =>
            Assert.Equal(ConsentState.BeforeConsent, observation.ConsentState));
        Assert.NotEmpty(result.NetworkRequestObservations);
        Assert.All(result.NetworkRequestObservations, observation =>
            Assert.Equal(ConsentState.BeforeConsent, observation.ConsentState));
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
}
