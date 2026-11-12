using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Tests.TestSupport;
using Microsoft.Playwright;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

public class WebsiteScannerTests
{
    [Fact]
    public async Task PassiveWording_CollectsCookiesAcrossThreeSnapshotsWithoutClicking()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = """
            <div role="dialog">We use cookies. By continuing to use this site, you consent to cookies.
                <button onclick="document.cookie = 'banner-clicked=1; path=/'">OK</button>
            </div>
            <script>
                document.cookie = 'initial=1; path=/';
                document.cookie = 'retained=1; path=/';
            </script>
            """;
        server.HtmlPages["/late-resource"] = "loaded";

        var detector = new Mock<IConsentPageScanner>();
        var detectionCount = 0;
        detector.Setup(value => value.ScanPageAsync(It.IsAny<Guid>(), It.IsAny<IPage>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid scanId, IPage page, CancellationToken token) =>
            {
                if (++detectionCount == 1)
                {
                    // Change the cookie jar after the initial read, then again during the follow-up wait.
                    await page.EvaluateAsync("""
                        () => {
                            document.cookie = 'initial=; Max-Age=0; path=/';
                            document.cookie = 'after-banner-check=1; path=/';
                            setTimeout(() => {
                                document.cookie = 'after-banner-check=; Max-Age=0; path=/';
                                document.cookie = 'after-wait=1; path=/';
                                fetch('/late-resource');
                            }, 1000);
                        }
                        """).WaitAsync(token);
                }

                return new ConsentScanResult
                {
                    Observation = new ConsentObservation
                    {
                        ScanId = scanId,
                        DetectionStatus = ConsentDetectionStatus.Detected,
                        PassiveConsentWordingText = "By continuing to use this site, you consent to cookies."
                    }
                };
            });

        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync, consentScanner: detector.Object);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/", timeout.Token);

        Assert.Equal(3, result.BeforeChoiceCookieSnapshotCount);
        Assert.Equal(new[] { "after-banner-check", "after-wait", "initial", "retained" },
            result.CookieObservations.Select(cookie => cookie.Name).OrderBy(name => name, StringComparer.Ordinal));
        Assert.All(result.CookieObservations, cookie => Assert.Equal(ConsentState.BeforeConsent, cookie.ConsentState));
        Assert.Contains(result.NetworkRequestObservations, request =>
            request.RequestUrl == server.Origin + "/late-resource" && request.ConsentState == ConsentState.BeforeConsent);
        Assert.Equal(RejectScenarioStatus.SettingsUnsupported, result.RejectResult?.Status);
        Assert.Equal(AcceptScenarioStatus.ControlMissing, result.AcceptResult?.Status);
    }

    [Fact]
    public async Task ScanAsync_ShouldRejectInternalTarget()
    {
        // Arrange
        var scanner =
            new WebsiteScanner(
                new Mock<IPrivacyPolicyLocator>().Object);

        var internalUrl =
            "http://127.0.0.1";

        // Act
        var exception =
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => scanner.ScanAsync(Guid.NewGuid(), internalUrl));

        // Assert
        Assert.Equal(
            "The target URL is not allowed.",
            exception.Message);
    }
}
