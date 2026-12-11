using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Infrastructure.Scanning.Forms;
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScanAsync_WithoutBanner_PreservesBeforeConsentCookiesAndLeavesChoicesUnmeasured(bool setsCookies)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = setsCookies
            ? """
                <html><body><h1>Welcome</h1>
                <script>
                    document.cookie = 'session=observed; path=/';
                    document.cookie = 'preference=observed; path=/';
                </script>
                </body></html>
                """
            : "<html><body><h1>Welcome</h1></body></html>";
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        // Use the real banner detector and both scenario scanners, not mocked outcomes.
        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/", timeout.Token);

        Assert.Equal(ConsentDetectionStatus.NotDetected, result.ConsentObservation?.DetectionStatus);
        Assert.Equal(2, result.BeforeChoiceCookieSnapshotCount);
        Assert.Equal(setsCookies ? new[] { "preference", "session" } : Array.Empty<string>(),
            result.CookieObservations.Select(cookie => cookie.Name).OrderBy(name => name, StringComparer.Ordinal));
        Assert.All(result.CookieObservations, cookie => Assert.Equal(ConsentState.BeforeConsent, cookie.ConsentState));
        Assert.NotNull(result.RejectResult);
        Assert.Equal(RejectScenarioStatus.ControlMissing, result.RejectResult.Status);
        Assert.Equal(RejectionMethod.None, result.RejectResult.RejectionMethod);
        Assert.Empty(result.RejectResult.Cookies);
        Assert.NotNull(result.AcceptResult);
        Assert.Equal(AcceptScenarioStatus.ControlMissing, result.AcceptResult.Status);
        Assert.Equal(AcceptanceMethod.None, result.AcceptResult.AcceptanceMethod);
        Assert.Empty(result.AcceptResult.Cookies);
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

    // FORM INTEGRATION TESTS --- DOES WEBSITESCANNER FIND FORMS AND FIELDS?
    [Fact]
    public async Task ScanAsync_WhenPageContainsForm_ReturnsFormObservations()
    {
        // Arrange
        await using var server = new PolicyTestServer();

        server.HtmlPages["/"] = """
        <html>
            <body>
                <form action="/contact" method="post">
                    <label for="email">Email</label>
                    <input
                        type="email"
                        id="email"
                        name="email"
                        required />

                    <label for="message">Message</label>
                    <textarea
                        id="message"
                        name="message"></textarea>

                    <button type="submit">Send</button>
                </form>
            </body>
        </html>
        """;

        var formScanner = new PlaywrightFormScanner(
            new FormFieldClassifier());

        var scanner = new WebsiteScanner(
            new PrivacyPolicyLocator(),
            server.IsAllowedAsync,
            timeoutMs: 10_000,
            playwrightFormScanner: formScanner);

        var scanId = Guid.NewGuid();

        using var timeout =
            new CancellationTokenSource(TimeSpan.FromSeconds(30));

        // Act
        var result = await scanner.ScanAsync(
            scanId,
            server.Origin + "/",
            timeout.Token);

        // Assert
        var form = Assert.Single(result.FormObservations);

        Assert.Equal(scanId, form.ScanId);
        Assert.Equal(server.Origin + "/", form.SourcePageUrl);
        Assert.Equal(server.Origin + "/contact", form.Action);
        Assert.Equal("POST", form.Method);

        Assert.Equal(2, form.FieldObservations.Count);

        var emailField = form.FieldObservations
            .Single(field => field.FieldName == "email");

        Assert.True(emailField.IsRequired);

        var messageField = form.FieldObservations
            .Single(field => field.FieldName == "message");

        Assert.NotEqual(Guid.Empty, emailField.FormFieldId);
        Assert.NotEqual(Guid.Empty, messageField.FormFieldId);
    }

    // DOES WEBSITESCANNER RETURN EMPTY LIST WHEN FORMS ARE NOT DETECTED?
    [Fact]
    public async Task ScanAsync_WhenPageContainsNoForms_ReturnsEmptyFormObservations()
    {
        // Arrange
        await using var server = new PolicyTestServer();

        server.HtmlPages["/"] = """
        <html>
            <body>
                <h1>Welcome</h1>
                <p>This page contains no forms.</p>
            </body>
        </html>
        """;

        var formScanner = new PlaywrightFormScanner(
            new FormFieldClassifier());

        var scanner = new WebsiteScanner(
            new PrivacyPolicyLocator(),
            server.IsAllowedAsync,
            timeoutMs: 10_000,
            playwrightFormScanner: formScanner);

        using var timeout =
            new CancellationTokenSource(TimeSpan.FromSeconds(30));

        // Act
        var result = await scanner.ScanAsync(
            Guid.NewGuid(),
            server.Origin + "/",
            timeout.Token);

        // Assert
        Assert.NotNull(result.FormObservations);
        Assert.Empty(result.FormObservations);
    }
    // DOES WEBSITESCANNER KEEP TRACK ON SEVERAL FORMS FROM THE SAME PAGE?
    [Fact]
    public async Task ScanAsync_WhenPageContainsMultipleForms_ReturnsAllForms()
    {
        // Arrange
        await using var server = new PolicyTestServer();

        server.HtmlPages["/"] = """
        <html>
            <body>
                <form id="contact" action="/contact" method="post">
                    <input type="email" name="email" />
                </form>

                <form id="login" action="/login" method="post">
                    <input type="text" name="username" />
                    <input type="password" name="password" />
                </form>
            </body>
        </html>
        """;

        var formScanner = new PlaywrightFormScanner(
            new FormFieldClassifier());

        var scanner = new WebsiteScanner(
            new PrivacyPolicyLocator(),
            server.IsAllowedAsync,
            timeoutMs: 10_000,
            playwrightFormScanner: formScanner);

        using var timeout =
            new CancellationTokenSource(TimeSpan.FromSeconds(30));

        // Act
        var result = await scanner.ScanAsync(
            Guid.NewGuid(),
            server.Origin + "/",
            timeout.Token);

        // Assert
        Assert.Equal(2, result.FormObservations.Count);

        Assert.Contains(result.FormObservations, form =>
            form.FieldObservations.Any(field =>
                field.FieldName == "email"));

        Assert.Contains(result.FormObservations, form =>
            form.FieldObservations.Any(field =>
                field.FieldName == "username"));
    }
}
