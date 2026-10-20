using GDPRScanner.Infrastructure.Tests.TestSupport;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Domain.Enums.Consent;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Tests.Consent;

public class ConsentScannerAdditionalTests
{
    private static ConsentScanner CreateScanner(PolicyTestServer server) => new(
        NullLogger<ConsentScanner>.Instance, server.IsAllowedAsync);

    // Custom pages keep each scenario independent of external websites.
    private static string Page(string content) =>
        "<!doctype html><html><head><meta charset='utf-8'></head><body>" +
        content + "</body></html>";

    [Theory]
    [InlineData("<button>Accept all</button>", true, false)]
    [InlineData("<button>Reject all</button>", false, true)]
    [InlineData("<button>Settings</button>", false, false)]
    [InlineData("", false, false)]
    public async Task ScanAsync_MissingControls_DoNotHideDetectedBanner(
        string controls, bool accept, bool reject)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/test-consent"] = Page(
            "<div role='dialog'><p>We use cookies.</p>" + controls + "</div>");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await CreateScanner(server).ScanAsync(
            Guid.NewGuid(), server.Origin + "/test-consent", timeout.Token);

        Assert.Equal(ConsentDetectionStatus.Detected, result.Observation.DetectionStatus);
        Assert.Equal(accept, result.Observation.AcceptControlDetected);
        Assert.Equal(reject, result.Observation.RejectControlDetected);
        Assert.Equal(accept, !string.IsNullOrWhiteSpace(result.AcceptSelector));
        Assert.Equal(reject, !string.IsNullOrWhiteSpace(result.RejectSelector));
        Assert.Null(result.Observation.ErrorMessage);
    }

    [Fact]
    public async Task ScanAsync_HiddenControls_AreNotReportedAsAvailable()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/test-consent"] = Page("""
            <div role="dialog"><p>We use cookies.</p>
                <button hidden>Accept all</button>
                <button style="display:none">Reject all</button>
            </div>
            """);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await CreateScanner(server).ScanAsync(
            Guid.NewGuid(), server.Origin + "/test-consent", timeout.Token);

        Assert.Equal(ConsentDetectionStatus.Detected, result.Observation.DetectionStatus);
        Assert.False(result.Observation.AcceptControlDetected);
        Assert.False(result.Observation.RejectControlDetected);
        Assert.Null(result.AcceptSelector);
        Assert.Null(result.RejectSelector);
    }

    [Theory]
    [InlineData("<button>Accept all</button><button>Reject all</button>")]
    [InlineData("<div role='dialog'><p>Subscribe to our newsletter</p><button>Accept all</button></div>")]
    [InlineData("<div id='cookie-banner' hidden>We use cookies.<button>Accept all</button></div>")]
    public async Task ScanAsync_UnrelatedOrHiddenElements_DoNotBecomeBanners(string content)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/test-consent"] = Page(content);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await CreateScanner(server).ScanAsync(
            Guid.NewGuid(), server.Origin + "/test-consent", timeout.Token);

        Assert.Equal(ConsentDetectionStatus.NotDetected, result.Observation.DetectionStatus);
        Assert.Null(result.Observation.ErrorMessage);
        Assert.False(result.Observation.AcceptControlDetected);
        Assert.False(result.Observation.RejectControlDetected);
        Assert.Null(result.AcceptSelector);
        Assert.Null(result.RejectSelector);
    }

    [Fact]
    public async Task ScanAsync_ButtonsOutsideBanner_AreNotConsentControls()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/test-consent"] = Page("""
            <button>Accept all</button><button>Reject all</button>
            <div role="dialog"><p>We use cookies.</p><button>Settings</button></div>
            """);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await CreateScanner(server).ScanAsync(
            Guid.NewGuid(), server.Origin + "/test-consent", timeout.Token);

        Assert.Equal(ConsentDetectionStatus.Detected, result.Observation.DetectionStatus);
        Assert.False(result.Observation.AcceptControlDetected);
        Assert.False(result.Observation.RejectControlDetected);
    }

    [Fact]
    public async Task ScanAsync_DelayedBanner_IsDetected()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/test-consent"] = Page("""
            <script>
                setTimeout(() => document.body.insertAdjacentHTML('beforeend',
                    '<div role="dialog">We use cookies.<button>Accept all</button><button>Reject all</button></div>'), 500);
            </script>
            """);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await CreateScanner(server).ScanAsync(
            Guid.NewGuid(), server.Origin + "/test-consent", timeout.Token);

        Assert.Equal(ConsentDetectionStatus.Detected, result.Observation.DetectionStatus);
        Assert.True(result.Observation.AcceptControlDetected);
        Assert.True(result.Observation.RejectControlDetected);
    }

    [Fact]
    public async Task ScanAsync_DoesNotClickControls_AndSelectorsIdentifyExpectedButtons()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/test-consent"] = Page("""
            <div role="dialog"><p>We use cookies.</p>
                <button id="accept">Accept all</button><button id="reject">Reject all</button>
            </div>
            <script>
                // A synchronous request records any click before the browser closes.
                document.addEventListener('click', () => {
                    const request = new XMLHttpRequest();
                    request.open('GET', '/consent-clicked', false);
                    request.send();
                });
            </script>
            """);
        server.HtmlPages["/consent-clicked"] = "recorded";
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await CreateScanner(server).ScanAsync(
            Guid.NewGuid(), server.Origin + "/test-consent", timeout.Token);

        Assert.Equal(ConsentDetectionStatus.Detected, result.Observation.DetectionStatus);
        Assert.DoesNotContain("/consent-clicked", server.ReceivedPaths);
        Assert.False(string.IsNullOrWhiteSpace(result.AcceptSelector));
        Assert.False(string.IsNullOrWhiteSpace(result.RejectSelector));

        // The scanner closes its context. Validate paths against the same static HTML.
        // This does not claim that paths survive dynamic DOM changes.
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync();
        await page.GotoAsync(server.Origin + "/test-consent");
        Assert.Equal(1, await page.Locator(result.AcceptSelector!).CountAsync());
        Assert.Equal(1, await page.Locator(result.RejectSelector!).CountAsync());
        Assert.Equal("accept", await page.Locator(result.AcceptSelector!).GetAttributeAsync("id"));
        Assert.Equal("reject", await page.Locator(result.RejectSelector!).GetAttributeAsync("id"));

        // Positive control: prove the fixture records a click when one actually happens.
        await page.Locator(result.AcceptSelector!).ClickAsync();
        Assert.Contains("/consent-clicked", server.ReceivedPaths);
    }

    [Theory]
    [InlineData("/unavailable")]
    [InlineData("/disconnect")]
    public async Task ScanAsync_RetrievalFailure_ReturnsFailed_AndNextScanStillWorks(string path)
    {
        await using var server = new PolicyTestServer();
        var scanner = CreateScanner(server);
        var scanId = Guid.NewGuid();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var failed = await scanner.ScanAsync(scanId, server.Origin + path, timeout.Token);

        Assert.Equal(ConsentDetectionStatus.Failed, failed.Observation.DetectionStatus);
        Assert.Equal(scanId, failed.Observation.ScanId);
        Assert.Equal(server.Origin + path, failed.Observation.SourcePageUrl);
        Assert.False(string.IsNullOrWhiteSpace(failed.Observation.ErrorMessage));
        Assert.Null(failed.AcceptSelector);
        Assert.Null(failed.RejectSelector);

        var next = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/consent", timeout.Token);
        Assert.Equal(ConsentDetectionStatus.Detected, next.Observation.DetectionStatus);
    }

    [Fact]
    public async Task ScanAsync_UnsafeTarget_IsNotRequested()
    {
        await using var server = new PolicyTestServer();
        // Production validation must reject loopback even though a real server is listening.
        var scanner = new ConsentScanner(NullLogger<ConsentScanner>.Instance);

        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/consent");

        Assert.Equal(ConsentDetectionStatus.Failed, result.Observation.DetectionStatus);
        Assert.Empty(server.ReceivedPaths);
    }

    [Fact]
    public async Task ScanAsync_AlreadyCancelled_DoesNotRequestPage()
    {
        await using var server = new PolicyTestServer();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateScanner(server).ScanAsync(Guid.NewGuid(), server.Origin, cancellation.Token));

        Assert.Empty(server.ReceivedPaths);
    }

    [Fact]
    public async Task ScanAsync_CancelledDuringNavigation_PropagatesCancellation()
    {
        await using var server = new PolicyTestServer();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var scan = CreateScanner(server).ScanAsync(
            Guid.NewGuid(), server.Origin + "/slow", cancellation.Token);
        try
        {
            await server.SlowRequestStarted.Task.WaitAsync(TimeSpan.FromSeconds(15));
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                scan.WaitAsync(TimeSpan.FromSeconds(10)));
        }
        finally
        {
            cancellation.Cancel();
            try { await scan; } catch (OperationCanceledException) { }
        }
    }
}
