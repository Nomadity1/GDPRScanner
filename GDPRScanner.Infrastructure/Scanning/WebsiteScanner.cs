using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;
using GDPRScanner.Infrastructure.Security;
using Microsoft.Playwright;


namespace GDPRScanner.Infrastructure.Scanning;

// Class collecting information from a scanned webpage
public class WebsiteScanner : IWebsiteScanner
{
    private readonly Func<string, Task<bool>> _isAllowed;
    private readonly float _timeoutMs;

    public WebsiteScanner(
        IPrivacyPolicyLocator privacyPolicyLocator)
        : this(UrlSafetyValidator.IsAllowedAsync)
    {
    }

    // Only tests can allow their own local server and shorten navigation timeouts.
    internal WebsiteScanner(Func<string, Task<bool>> isAllowed, float timeoutMs = 30_000)
    {
        _isAllowed = isAllowed;
        _timeoutMs = timeoutMs;
    }
    public async Task<WebsiteScanResult> ScanAsync(
        string url,
        CancellationToken cancellationToken = default)
    {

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
        return await CollectAsync(context, url, cancellationToken).WaitAsync(cancellationToken);
    }

    private async Task<WebsiteScanResult> CollectAsync(
        IBrowserContext context, string url, CancellationToken cancellationToken)
    {

        // Block unsafe browser requests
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

        // Create list of observations to be collected from the page
        var linkElements = await page.Locator("a").AllAsync();

        var candidates = new List<PrivacyPolicyLinkCandidate>();

        foreach (var link in linkElements)
        {
            cancellationToken.ThrowIfCancellationRequested();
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


        // Check cancellation before returning the collected scan data.
        cancellationToken.ThrowIfCancellationRequested();

        // Return the scanned page URL and the privacy-policy link candidates
        // so the application layer can locate and fetch the policy.
        return new WebsiteScanResult
        {
            SourcePageUrl = page.Url,
            PolicyLinkCandidates = candidates
        };

    }
}
