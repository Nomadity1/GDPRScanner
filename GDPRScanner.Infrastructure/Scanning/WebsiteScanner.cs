using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Infrastructure.Security;
using Microsoft.Playwright;


namespace GDPRScanner.Infrastructure.Scanning;

// Class collecting information from a scanned webpage
public class WebsiteScanner : IWebsiteScanner
{
    private readonly IPrivacyPolicyLocator _privacyPolicyLocator;

    public WebsiteScanner(
        IPrivacyPolicyLocator privacyPolicyLocator)
    {
        _privacyPolicyLocator = privacyPolicyLocator;
    }
    public async Task ScanAsync(
        string url,
        CancellationToken cancellationToken = default)
    {

        cancellationToken.ThrowIfCancellationRequested();

        // Validate the target URL before opening the browser
        if (!await UrlSafetyValidator.IsAllowedAsync(url))
        {
            throw new InvalidOperationException(
                "The target URL is not allowed.");
        }

        // Create a Playwright instance to handle browser automation
        using var playwright = await Playwright.CreateAsync();

        // Launch a Chromium browser in headless mode
        // headless mode = the browser runs without a graphical user interface
        await using var browser =
            await playwright.Chromium.LaunchAsync(
                new BrowserTypeLaunchOptions
                {
                    Headless = true
                });

        // Create an isolated browser context with lifespan over one scan
        await using var context =
            await browser.NewContextAsync();

        // Block unsafe browser requests
        await context.RouteAsync(
            "**/*",
            async route =>
            {
                var requestUrl = route.Request.Url;

                if (!await UrlSafetyValidator.IsAllowedAsync(
                        requestUrl))
                {
                    await route.AbortAsync(
                        "blockedbyclient");

                    return;
                }

                await route.ContinueAsync();
            });

        // Create a new page within the browser context
        var page = await context.NewPageAsync();

        cancellationToken.ThrowIfCancellationRequested();

        // Navigate to the target URL and wait until the DOM content is fully loaded
        await page.GotoAsync(
            url,
            new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded
            });

        // Check the final URL after possible redirects
        if (!await UrlSafetyValidator.IsAllowedAsync(page.Url))
        {
            throw new InvalidOperationException(
                "The final URL is not allowed.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Create list of observations to be collected from the page
        var linkElements = await page.Locator("a").AllAsync();

        var candidates = new List<PrivacyPolicyLinkCandidate>();

        foreach (var link in linkElements)
        {
            var href = await link.GetAttributeAsync("href");

            if (string.IsNullOrWhiteSpace(href))
                continue;

            var text = (await link.InnerTextAsync()).Trim();

            candidates.Add(new PrivacyPolicyLinkCandidate
            {
                Href = href,
                LinkText = text
            });
        }

        // Throwing an exception if tokens signal to cancel operation i.e. termination of tasks
        cancellationToken.ThrowIfCancellationRequested();

        // Here we may later CALL and RETURN observations etc. 

    }
}
