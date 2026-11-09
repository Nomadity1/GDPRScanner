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

namespace GDPRScanner.Infrastructure.Tests.Consent;

public class SwedishConsentLabelsTests
{
    [Theory]
    [InlineData(true, "Jag godkänner", "Nej tack")]
    [InlineData(false, "Jag godkänner", "Nej tack")]
    [InlineData(true, "ACCEPTERA COOKIES", "AVVISA ALLA")]
    [InlineData(false, "ACCEPTERA COOKIES", "AVVISA ALLA")]
    [InlineData(true, "Accept Cookies", "Reject All")]
    [InlineData(false, "Accept Cookies", "Reject All")]
    [InlineData(true, "Ja, jag godkänner alla kakor", "Nej, jag godkänner bara nödvändiga kakor")]
    [InlineData(false, "Ja, jag godkänner alla kakor", "Nej, jag godkänner bara nödvändiga kakor")]
    public async Task Banner_DetectsAndClicksRecognizedChoice(bool accept, string acceptLabel, string rejectLabel)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/swedish-consent"] = $"""
            <html><body><div class="fk-cookie-warning"><div class="cookie-warning"><div class="cookie-warning-content">
            <p>Cookies hjälper oss att förbättra din upplevelse. Du bestämmer.</p>
            <button id="yes" onclick="document.body.dataset.choice='accepted'">{acceptLabel}</button>
            <button id="no" onclick="document.body.dataset.choice='rejected'">{rejectLabel}</button>
            <button>Fler val</button>
            </div></div></div></body></html>
            """;
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        await using var context = await browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync(server.Origin + "/swedish-consent");
        var detector = new ConsentScanner(NullLogger<ConsentScanner>.Instance);
        var consent = await detector.ScanPageAsync(Guid.NewGuid(), page);
        Assert.Equal(ConsentDetectionStatus.Detected, consent.Observation.DetectionStatus);
        Assert.True(consent.Observation.AcceptControlDetected);
        Assert.True(consent.Observation.RejectControlDetected);

        var domains = new DomainPartyClassifier(new PublicSuffixDomainResolver());
        var cookies = new CookiePartyClassifier(domains);
        var network = new NetworkPartyClassifier(domains);
        if (accept)
        {
            var result = await new AcceptPageScanner(cookies, network).ScanAsync(page, consent);
            Assert.Equal(AcceptScenarioStatus.Completed, result.Status);
        }
        else
        {
            var result = await new RejectPageScanner(cookies, network).ScanAsync(page, consent);
            Assert.Equal(RejectScenarioStatus.Completed, result.Status);
            Assert.Equal(RejectionMethod.DirectControl, result.RejectionMethod);
        }
        Assert.Equal(accept ? "accepted" : "rejected", await page.Locator("body").GetAttributeAsync("data-choice"));
    }

    [Fact]
    public async Task NecessaryOnlyChoice_IsRejectedByAcceptScanner_EvenWithStaleAcceptSelector()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        await using var context = await browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <div class="cookie-warning">Vi använder kakor.
            <button id="necessary" onclick="document.body.dataset.clicked='true'">
            Nej, jag godkänner bara nödvändiga kakor</button></div>
            """);
        var detector = new ConsentScanner(NullLogger<ConsentScanner>.Instance);
        var consent = await detector.ScanPageAsync(Guid.NewGuid(), page);
        Assert.Equal(ConsentDetectionStatus.Detected, consent.Observation.DetectionStatus);
        Assert.False(consent.Observation.AcceptControlDetected);
        Assert.True(consent.Observation.RejectControlDetected);

        // Revalidate the selected button before clicking even if an earlier observation was stale.
        var staleConsent = new ConsentScanResult
        {
            Observation = new ConsentObservation
            {
                DetectionStatus = ConsentDetectionStatus.Detected,
                AcceptControlDetected = true
            },
            AcceptSelector = "#necessary"
        };
        var domains = new DomainPartyClassifier(new PublicSuffixDomainResolver());
        var scanner = new AcceptPageScanner(new CookiePartyClassifier(domains), new NetworkPartyClassifier(domains));
        var result = await scanner.ScanAsync(page, staleConsent);

        Assert.Equal(AcceptScenarioStatus.InteractionFailed, result.Status);
        Assert.Null(await page.Locator("body").GetAttributeAsync("data-clicked"));
    }

    [Fact]
    public async Task BannerRenderedBeforeButtons_WaitsForBothChoices()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        await using var context = await browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("<div id='onetrust-banner-sdk'>Vi använder cookies.</div>");
        // Start detection against an existing banner before the page script inserts its buttons.
        var detector = new ConsentScanner(NullLogger<ConsentScanner>.Instance);
        var detection = detector.ScanPageAsync(Guid.NewGuid(), page);
        await page.EvaluateAsync("""
            () => setTimeout(() => {
                document.querySelector('#onetrust-banner-sdk').insertAdjacentHTML('beforeend',
                    '<button>ACCEPTERA COOKIES</button><button>AVVISA ALLA</button>');
            }, 400)
            """);

        var result = await detection;

        Assert.Equal(ConsentDetectionStatus.Detected, result.Observation.DetectionStatus);
        Assert.True(result.Observation.AcceptControlDetected);
        Assert.True(result.Observation.RejectControlDetected);
    }

    [Fact]
    public async Task SwedishChoiceOutsideConsentContext_DoesNotBecomeABanner()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        await using var context = await browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("<div role='dialog'>Vill du köpa ett abonnemang?<button>Jag godkänner</button><button>Nej tack</button></div>");
        var result = await new ConsentScanner(NullLogger<ConsentScanner>.Instance).ScanPageAsync(Guid.NewGuid(), page);
        Assert.Equal(ConsentDetectionStatus.NotDetected, result.Observation.DetectionStatus);
        Assert.False(result.Observation.AcceptControlDetected);
        Assert.False(result.Observation.RejectControlDetected);
    }
}
