using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Application.Services.Network;

using GDPRScanner.Domain.Enums.Consent;

using GDPRScanner.Infrastructure.Domains;
using GDPRScanner.Infrastructure.Scanning.Consent;

using Microsoft.Playwright;

using Xunit;

namespace GDPRScanner.Infrastructure.Tests.Consent;

public sealed class BeforeConsentObserverTests
{
    [Fact]
    public async Task InitialNavigation_RecordsRequestsAsBeforeConsent()
    {
        using var playwright = await Playwright.CreateAsync();

        await using var browser = await playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions
            {
                Headless = true
            });

        var context = await browser.NewContextAsync();
        var page = await context.NewPageAsync();

        var observer = new BeforeConsentObserver(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

        observer.Start(page);

        try
        {
            await page.GotoAsync(
                "data:text/html,<html><body>Initial page</body></html>",
                new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.Load
                });

            var observations = observer.GetNetworkObservations();

            Assert.All(
                observations,
                observation => Assert.Equal(
                    ConsentState.BeforeConsent,
                    observation.ConsentState));
        }
        finally
        {
            observer.Stop(page);
            await context.CloseAsync();
        }
    }
    [Fact]
    public async Task CapturedCookies_AreMarkedBeforeConsent()
    {
        using var playwright = await Playwright.CreateAsync();

        await using var browser = await playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions
            {
                Headless = true
            });

        var context = await browser.NewContextAsync();
        var page = await context.NewPageAsync();

        try
        {
            await context.AddCookiesAsync(
            [
                new Microsoft.Playwright.Cookie
            {
                Name = "test-cookie",
                Value = "test-value",
                Url = "https://example.com"
            }
            ]);

            var observer = new BeforeConsentObserver(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())));

            var observations = await observer.CaptureCookiesAsync(
                context,
                "https://example.com/",
                CancellationToken.None);

            var cookie = Assert.Single(observations);

            Assert.Equal("test-cookie", cookie.Name);

            Assert.Equal(
                ConsentState.BeforeConsent,
                cookie.ConsentState);
        }
        finally
        {
            await context.CloseAsync();
        }
    }
}
