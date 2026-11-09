using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Application.Services.Network;

using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Enums.Consent;

using GDPRScanner.Infrastructure.Domains;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Infrastructure.Tests.TestSupport;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;

using Moq;

namespace GDPRScanner.Infrastructure.Tests.Consent;

public class RejectPageScannerTests
{
    // Build a detection result for tests that focus on the Reject attempt.
    private static ConsentScanResult DetectedReject(
        string? selector = "#reject")
    {
        return new ConsentScanResult
        {
            Observation = new ConsentObservation
            {
                DetectionStatus = ConsentDetectionStatus.Detected,
                RejectControlDetected = true
            },
            RejectSelector = selector
        };
    }

    // Every browser test gets its own server, browser and clean context.
    private static async Task WithPageAsync(
        string body,
        Func<IPage, PolicyTestServer, Task> test)
    {
        await using var server = new PolicyTestServer();

        server.HtmlPages["/reject-test"] =
            """
            <!doctype html>
            <html>
            <head>
                <meta charset="utf-8">
            </head>
            <body>
            """
            + body +
            """
            </body>
            </html>
            """;

        server.HtmlPages["/after-reject"] = "Recorded";

        using var playwright = await Playwright.CreateAsync();

        await using var browser =
            await playwright.Chromium.LaunchAsync();

        await using var context =
            await browser.NewContextAsync();

        var page = await context.NewPageAsync();

        page.SetDefaultTimeout(5_000);

        await page.GotoAsync(
            server.Origin + "/reject-test");

        await test(page, server);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, "#reject")]
    [InlineData(true, null)]
    [InlineData(true, "   ")]
    public async Task ScanAsync_MissingDirectReject_ProbesSupportedSettings(
        bool controlDetected,
        string? selector)
    {
        // A missing direct control allows only a probe for the supported settings dialog.
        var page = new Mock<IPage>(MockBehavior.Strict);
        var banner = new Mock<ILocator>(MockBehavior.Strict);
        banner.Setup(x => x.CountAsync()).ReturnsAsync(0);
        page.Setup(x => x.Locator("#CybotCookiebotDialog", It.IsAny<PageLocatorOptions>())).Returns(banner.Object);

        var consentResult = new ConsentScanResult
        {
            Observation = new ConsentObservation
            {
                DetectionStatus = ConsentDetectionStatus.Detected,
                RejectControlDetected = controlDetected
            },
            RejectSelector = selector
        };

        var scanner = new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

        var result = await scanner.ScanAsync(
            page.Object,
            consentResult);

        Assert.Equal(
            RejectScenarioStatus.SettingsUnsupported,
            result.Status);

        Assert.Empty(result.Cookies);
        Assert.Empty(result.NetworkRequests);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));

        banner.Verify(x => x.CountAsync(), Times.Once);
        page.Verify(x => x.Locator("#CybotCookiebotDialog", It.IsAny<PageLocatorOptions>()), Times.Once);
        page.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ScanAsync_SuccessfulReject_CapturesRejectedObservations()
    {
        await WithPageAsync(
            """
            <script>
                document.cookie = "beforeCookie=present; path=/";

                function rejectConsent() {
                    document.cookie =
                        "beforeCookie=; Max-Age=0; path=/";

                    document.cookie =
                        "consentChoice=rejected; path=/";

                    fetch("/after-reject");

                    document.getElementById("cookie-banner").remove();
                }
            </script>

            <div id="cookie-banner" role="dialog">
                <p>We use cookies.</p>
                <button id="reject" onclick="rejectConsent()">
                    Reject all
                </button>
            </div>
            """,
            async (page, server) =>
            {
                // Verify the initial cookie before the Reject attempt.
                var beforeCookies = await page.Context.CookiesAsync();

                Assert.Contains(
                    beforeCookies,
                    cookie => cookie.Name == "beforeCookie");

                // Use real consent detection to obtain the Reject selector.
                var consentScanner = new ConsentScanner(
                    NullLogger<ConsentScanner>.Instance,
                    server.IsAllowedAsync);

                var consentResult =
                    await consentScanner.ScanPageAsync(
                        Guid.NewGuid(),
                        page);

                Assert.True(
                    consentResult.Observation.RejectControlDetected);

                var scanner = new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

                using var timeout = new CancellationTokenSource(
                    TimeSpan.FromSeconds(30));

                var result = await scanner.ScanAsync(
                    page,
                    consentResult,
                    timeout.Token);

                Assert.Equal(
                    RejectScenarioStatus.Completed,
                    result.Status);

                Assert.Null(result.ErrorMessage);

                // Cookies reflect the state after the click.
                Assert.Contains(
                    result.Cookies,
                    cookie => cookie.Name == "consentChoice");

                Assert.DoesNotContain(
                    result.Cookies,
                    cookie => cookie.Name == "beforeCookie");

                // The listener must capture requests triggered by the click.
                Assert.Contains(
                    result.NetworkRequests,
                    request =>
                        request.RequestUrl == server.Origin + "/after-reject");

                // Initial navigation happened before Reject observation began.
                Assert.DoesNotContain(
                    result.NetworkRequests,
                    request =>
                        request.RequestUrl == server.Origin + "/reject-test");

                Assert.All(
                    result.Cookies,
                    cookie => Assert.Equal(
                        ConsentState.Rejected,
                        cookie.ConsentState));

                Assert.All(
                    result.NetworkRequests,
                    request => Assert.Equal(
                        ConsentState.Rejected,
                        request.ConsentState));

                Assert.False(page.IsClosed);
            });
    }

    [Theory]
    [InlineData("<p>The Reject button has been removed.</p>")]
    [InlineData(
        "<button id='reject' hidden>Reject all</button>")]
    [InlineData(
        "<button id='reject' disabled>Reject all</button>")]
    [InlineData(
        "<button id='reject' aria-disabled='true'>Reject all</button>")]
    [InlineData(
        "<button id='reject'>Accept all</button>")]
    [InlineData(
        "<button id='reject'>Reject all</button>" +
        "<button id='reject'>Reject all</button>")]
    public async Task ScanAsync_UnusableOrChangedControl_DoesNotClick(
        string controls)
    {
        await WithPageAsync(
            controls +
            """
            <script>
                document.addEventListener("click", () => {
                    document.body.dataset.clicked = "yes";
                });
            </script>
            """,
            async (page, _) =>
            {
                var scanner = new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

                var result = await scanner.ScanAsync(
                    page,
                    DetectedReject());

                Assert.Equal(
                    RejectScenarioStatus.InteractionFailed,
                    result.Status);

                Assert.Empty(result.Cookies);
                Assert.Empty(result.NetworkRequests);
                Assert.False(
                    string.IsNullOrWhiteSpace(result.ErrorMessage));

                // No other button should be clicked as a fallback.
                Assert.Null(
                    await page.Locator("body")
                        .GetAttributeAsync("data-clicked"));

                Assert.False(page.IsClosed);
            });
    }

    [Fact]
    public async Task ScanAsync_CoveredControl_ReturnsInteractionFailed()
    {
        await WithPageAsync(
            """
            <button id="reject"
                    onclick="document.body.dataset.clicked = 'yes'">
                Reject all
            </button>

            <div style="
                position: fixed;
                inset: 0;
                z-index: 9999;
                background: white;">
                Overlay
            </div>
            """,
            async (page, _) =>
            {
                var scanner = new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

                using var timeout = new CancellationTokenSource(
                    TimeSpan.FromSeconds(30));

                var result = await scanner.ScanAsync(
                    page,
                    DetectedReject(),
                    timeout.Token);

                // Playwright must not force the click through the overlay.
                Assert.Equal(
                    RejectScenarioStatus.InteractionFailed,
                    result.Status);

                Assert.Empty(result.Cookies);
                Assert.Empty(result.NetworkRequests);

                Assert.Null(
                    await page.Locator("body")
                        .GetAttributeAsync("data-clicked"));

                Assert.False(page.IsClosed);
            });
    }

    [Fact]
    public async Task ScanAsync_InvalidSelector_ReturnsInteractionFailed()
    {
        await WithPageAsync(
            "<button id='reject'>Reject all</button>",
            async (page, _) =>
            {
                var scanner = new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

                var result = await scanner.ScanAsync(
                    page,
                    DetectedReject("css=["));

                Assert.Equal(
                    RejectScenarioStatus.InteractionFailed,
                    result.Status);

                Assert.False(
                    string.IsNullOrWhiteSpace(result.ErrorMessage));

                Assert.False(page.IsClosed);
            });
    }

    [Fact]
    public async Task ScanAsync_PageCheckThrows_ReturnsInteractionFailed()
    {
        var page = new Mock<IPage>();

        page.Setup(value => value.Locator(
                It.IsAny<string>(),
                It.IsAny<PageLocatorOptions>()))
            .Throws(new PlaywrightException(
                "Simulated page failure."));

        var scanner = new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

        var result = await scanner.ScanAsync(
            page.Object,
            DetectedReject());

        Assert.Equal(
            RejectScenarioStatus.InteractionFailed,
            result.Status);

        Assert.Empty(result.Cookies);
        Assert.Empty(result.NetworkRequests);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task ScanAsync_CookieCaptureFails_ReturnsObservationFailed()
    {
        var page = new Mock<IPage>();
        var control = new Mock<ILocator>();
        var context = new Mock<IBrowserContext>();

        // Set up a control that passes all checks and can be clicked.
        page.Setup(value => value.Locator(
                It.IsAny<string>(),
                It.IsAny<PageLocatorOptions>()))
            .Returns(control.Object);

        page.Setup(value => value.GetByRole(
                AriaRole.Button,
                It.IsAny<PageGetByRoleOptions>()))
            .Returns(control.Object);

        page.SetupGet(value => value.Context)
            .Returns(context.Object);

        control.Setup(value => value.And(
                It.IsAny<ILocator>()))
            .Returns(control.Object);

        control.Setup(value => value.CountAsync())
            .ReturnsAsync(1);

        control.Setup(value => value.IsVisibleAsync(
                It.IsAny<LocatorIsVisibleOptions>()))
            .ReturnsAsync(true);

        control.Setup(value => value.IsEnabledAsync(
                It.IsAny<LocatorIsEnabledOptions>()))
            .ReturnsAsync(true);

        control.Setup(value => value.ClickAsync(
                It.IsAny<LocatorClickOptions>()))
            .Returns(Task.CompletedTask);

        // The click succeeds, but the following cookie measurement fails.
        // This Playwright version has a separate parameterless CookiesAsync method.
        context.Setup(value => value.CookiesAsync())
            .ThrowsAsync(new PlaywrightException(
                "Simulated cookie capture failure."));

        var scanner = new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

        var result = await scanner.ScanAsync(
            page.Object,
            DetectedReject());

        Assert.Equal(
            RejectScenarioStatus.ObservationFailed,
            result.Status);
        Assert.Equal(RejectionMethod.DirectControl, result.RejectionMethod);

        Assert.Empty(result.Cookies);
        Assert.Empty(result.NetworkRequests);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));

        control.Verify(
            value => value.ClickAsync(
                It.IsAny<LocatorClickOptions>()),
            Times.Once);

        // Verify that cookie capture reached the configured failure.
        context.Verify(value => value.CookiesAsync(), Times.Once);

        // The listener must be removed even when measurement fails.
        page.VerifyRemove(
            value => value.Request -=
                It.IsAny<EventHandler<IRequest>>(),
            Times.Once);
    }

    [Fact]
    public async Task ScanAsync_AlreadyCancelled_DoesNotUsePage()
    {
        var page = new Mock<IPage>(MockBehavior.Strict);
        var scanner = new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => scanner.ScanAsync(
                page.Object,
                DetectedReject(),
                cancellation.Token));

        page.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ScanAsync_CancelledAfterClick_PropagatesCancellation()
    {
        await WithPageAsync(
            """
            <button id="reject"
                    onclick="fetch('/after-reject')">
                Reject all
            </button>
            """,
            async (page, _) =>
            {
                var scanner = new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

                using var cancellation = new CancellationTokenSource(
                    TimeSpan.FromSeconds(30));

                // Cancel when the click triggers its request.
                void CancelAfterClick(object? sender, IRequest request)
                {
                    if (request.Url.EndsWith("/after-reject"))
                    {
                        cancellation.Cancel();
                    }
                }

                page.Request += CancelAfterClick;

                try
                {
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(
                        () => scanner.ScanAsync(
                            page,
                            DetectedReject(),
                            cancellation.Token));

                    // RejectPageScanner must not close the caller's session.
                    Assert.False(page.IsClosed);
                }
                finally
                {
                    page.Request -= CancelAfterClick;
                }
            });
    }
}