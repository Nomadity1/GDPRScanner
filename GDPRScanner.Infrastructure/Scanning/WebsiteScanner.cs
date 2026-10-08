using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;
using GDPRScanner.Infrastructure.Security;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning;

// Class collecting information from a scanned webpage
public class WebsiteScanner : IWebsiteScanner
{
    private readonly IPrivacyPolicyLocator _privacyPolicyLocator;
    private readonly Func<string, Task<bool>> _isAllowed;
    private readonly float _timeoutMs;

    public WebsiteScanner(
        IPrivacyPolicyLocator privacyPolicyLocator)
        : this(privacyPolicyLocator, UrlSafetyValidator.IsAllowedAsync)
    {
    }

    // Only tests can allow their own local server and shorten navigation timeouts.
    internal WebsiteScanner(IPrivacyPolicyLocator privacyPolicyLocator, 
        Func<string, Task<bool>> isAllowed, float timeoutMs = 30_000)
    {
        _privacyPolicyLocator = privacyPolicyLocator;
        _isAllowed = isAllowed;
        _timeoutMs = timeoutMs;
    }

    // SCAN TASK
    public async Task<WebsiteScanResult> ScanAsync(
        Guid scanId,
        string url,
        CancellationToken cancellationToken = default)
    {
        _ = scanId;
        cancellationToken.ThrowIfCancellationRequested();

        // Validate the target URL before opening the browser
        if (!await _isAllowed(url).WaitAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The target URL is not allowed.");
        }

        // Create a Playwright instance to handle browser automation
        using var playwright = await Playwright.CreateAsync();

        cancellationToken.ThrowIfCancellationRequested();

        // Launch a Chromium browser in headless mode
        // headless mode = the browser runs without a graphical user interface
        await using var browser =
            await playwright.Chromium.LaunchAsync(
                new BrowserTypeLaunchOptions
                {
                    Headless = true,
                    Timeout = 30_000
                });

        cancellationToken.ThrowIfCancellationRequested();

        // Create an isolated browser context with lifespan over one scan
        await using var context =
            await browser.NewContextAsync(new BrowserNewContextOptions
            {
                ServiceWorkers = ServiceWorkerPolicy.Block
            });

        context.SetDefaultTimeout(_timeoutMs);

        // Cancellation stops waiting immediately; disposal closes the active page.
        return await CollectAsync(scanId, context, url, 
            cancellationToken).WaitAsync(cancellationToken);
    }

    // COLLECT TASK
    private async Task<WebsiteScanResult> CollectAsync(
        Guid scanId, IBrowserContext context, 
        string url, CancellationToken cancellationToken)
    {

        // Allow safe and block unsafe browser requests
        await context.RouteAsync(
            "**/*",
            async route =>
            {
                var requestUrl = route.Request.Url;

                if (!await _isAllowed(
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
        var response = await page.GotoAsync(
            url,
            new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = _timeoutMs
            });

        cancellationToken.ThrowIfCancellationRequested();

        // A failed source page must not be reported as a successful empty search.
        if (response is null || !response.Ok)
            throw new HttpRequestException("The scanned page could not be retrieved.");

        // Check the final URL after possible redirects
        if (!await _isAllowed(page.Url).WaitAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The final URL is not allowed.");
        }

        // Capture links in one browser operation. Indexed locators can shift while
        // page scripts insert banners or navigation links, causing links to be skipped.
        var candidates = await page.Locator("a[href]")
            .EvaluateAllAsync<PrivacyPolicyLinkCandidate[]>("""
                elements => elements
                    .map(element => ({
                        Href: element.getAttribute('href') || '',
                        LinkText: (element.innerText || '').trim()
                    }))
                    .filter(candidate => candidate.Href.trim().length > 0)
                """);

        var observation =
            _privacyPolicyLocator.Locate(
                scanId,
                page.Url,
                candidates);

        // Check cancellation before returning the collected scan data.
        cancellationToken.ThrowIfCancellationRequested();

        // Return the scanned page id, URL, candidates and observations
        //      so the application layer can locate and fetch the policy.
        return new WebsiteScanResult
        {
            ScanId = scanId,
            SourcePageUrl = page.Url,
            PolicyLinkCandidates = candidates,
            PrivacyPolicyObservation = observation
        };

    }
}
