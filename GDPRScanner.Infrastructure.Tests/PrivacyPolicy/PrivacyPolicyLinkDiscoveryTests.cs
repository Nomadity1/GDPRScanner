using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Tests.PrivacyPolicy;

[Trait("Category", "BrowserIntegration")]
public class PrivacyPolicyLinkDiscoveryTests
{
    [Fact]
    public async Task FindsFooterPolicyInsertedAfterOtherLinks()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        var page = await browser.NewPageAsync();
        await page.SetContentAsync("""
            <a href="/kontakt">Kontakt</a>
            <script>
                setTimeout(() => {
                    const link = document.createElement('a');
                    link.href = '/om-oss/behandling-av-personuppgifter/';
                    link.textContent = 'Behandling av personuppgifter';
                    document.body.append(link);
                }, 500);
            </script>
            """);
        var scanId = Guid.NewGuid();
        var (candidates, observation) = await new PrivacyPolicyLinkDiscovery(new PrivacyPolicyLocator())
            .FindAsync(page, scanId, "https://example.com/", CancellationToken.None);

        Assert.Equal(PolicyDetectionStatus.Found, observation.DetectionStatus);
        Assert.Equal("https://example.com/om-oss/behandling-av-personuppgifter", observation.PolicyUrl);
        Assert.Equal("Behandling av personuppgifter", observation.MatchedLinkText);
        Assert.Equal(scanId, observation.ScanId);
        Assert.Contains(candidates, candidate => candidate.Href == "/kontakt");
    }

    [Theory]
    [InlineData("<title>Radware Page</title><p>Verifying your browser before proceeding...</p>", PolicyDetectionStatus.CouldNotCheck, false)]
    [InlineData("<title>Home</title><a href='/kontakt'>Kontakt</a>", PolicyDetectionStatus.NotDetected, true)]
    [InlineData("<title>Home</title><p>We explain why checking your browser can be useful.</p>", PolicyDetectionStatus.NotDetected, true)]
    public async Task DistinguishesAccessChecksFromCompletedSearches(string html, PolicyDetectionStatus expected, bool searchCompleted)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        var page = await browser.NewPageAsync();
        await page.SetContentAsync(html);
        var (_, observation) = await new PrivacyPolicyLinkDiscovery(new PrivacyPolicyLocator(), TimeSpan.Zero)
            .FindAsync(page, Guid.NewGuid(), "https://example.com/", CancellationToken.None);

        Assert.Equal(expected, observation.DetectionStatus);
        Assert.Equal(searchCompleted, observation.SearchCompleted);
        Assert.Null(observation.PolicyUrl);
    }

    [Fact]
    public async Task FindsPolicyAfterTemporaryAccessCheckReplacesItsContent()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        var page = await browser.NewPageAsync();
        await page.SetContentAsync("""
            <p>Verifying your browser before proceeding...</p>
            <script>
                setTimeout(() => {
                    document.body.innerHTML = '<a href="/privacy">Privacy Policy</a>';
                }, 500);
            </script>
            """);
        var (_, observation) = await new PrivacyPolicyLinkDiscovery(new PrivacyPolicyLocator())
            .FindAsync(page, Guid.NewGuid(), "https://example.com/", CancellationToken.None);

        Assert.Equal(PolicyDetectionStatus.Found, observation.DetectionStatus);
        Assert.True(observation.SearchCompleted);
    }

    [Fact]
    public async Task StopsWaitingWhenScanIsCancelled()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        var page = await browser.NewPageAsync();
        await page.SetContentAsync("<p>No links yet</p>");
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new PrivacyPolicyLinkDiscovery(new PrivacyPolicyLocator())
                .FindAsync(page, Guid.NewGuid(), "https://example.com/", cancellation.Token));
    }
}
