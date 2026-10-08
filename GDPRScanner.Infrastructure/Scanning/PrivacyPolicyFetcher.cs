using GDPRScanner.Application.Abstractions;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Infrastructure.Security;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning;

// Retrieves visible content from an identified privacy-policy page.
public class PrivacyPolicyFetcher : IPrivacyPolicyFetcher
{
    private readonly Func<Task<IPlaywright>> _createPlaywright;
    private readonly Func<string, Task<bool>> _isAllowed;
    private readonly float _timeoutMs;

    public PrivacyPolicyFetcher()
        : this(Playwright.CreateAsync, UrlSafetyValidator.IsAllowedAsync)
    {
    }

    // Tests can supply controlled browser responses without network access.
    internal PrivacyPolicyFetcher(
        Func<Task<IPlaywright>> createPlaywright,
        Func<string, Task<bool>> isAllowed,
        float timeoutMs = 30_000)
    {
        _createPlaywright = createPlaywright;
        _isAllowed = isAllowed;
        _timeoutMs = timeoutMs;
    }

    public async Task<PrivacyPolicy> FetchAsync(
        Guid observationId,
        string policyUrl,
        CancellationToken cancellationToken = default)
    {
        // Stop immediately if the operation has already been cancelled.
        cancellationToken.ThrowIfCancellationRequested();

        // Validate the requested URL before opening a browser.
        if (!await _isAllowed(policyUrl).WaitAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The policy URL is not allowed.");
        }

        // Create a dedicated Playwright instance for this fetch operation.
        using var playwright = await _createPlaywright();
        cancellationToken.ThrowIfCancellationRequested();

        try
        {

            // Launch Chromium without displaying a browser window.
            await using var browser =
                await playwright.Chromium.LaunchAsync(
                    new BrowserTypeLaunchOptions
                    {
                        Headless = true,
                        Timeout = 30_000
                    });

            cancellationToken.ThrowIfCancellationRequested();

            // Use an isolated browser context for this policy request.
            await using var context =
                await browser.NewContextAsync(new BrowserNewContextOptions
                {
                    ServiceWorkers = ServiceWorkerPolicy.Block
                });

            // Bound navigation and extraction, including pages with no body element.
            context.SetDefaultTimeout(_timeoutMs);

            // On cancellation, stop awaiting page work and dispose the context/browser.
            return await ReadPolicyAsync(context, observationId, policyUrl, cancellationToken)
                .WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (System.TimeoutException ex)
        {
            // Application services handle retrieval timeouts without losing the link.
            throw new System.TimeoutException("Policy retrieval timed out.", ex);
        }
        catch (PlaywrightException ex)
        {
            throw new HttpRequestException("The policy page could not be retrieved.", ex);
        }
    }

    private async Task<PrivacyPolicy> ReadPolicyAsync(
        IBrowserContext context,
        Guid observationId,
        string policyUrl,
        CancellationToken cancellationToken)
    {

        // Inspect every browser request made by the policy page.
        await context.RouteAsync(
            "**/*",
            async route =>
            {
                // Block requests to unsafe or internal destinations.
                if (!await _isAllowed(
                        route.Request.Url))
                {
                    await route.AbortAsync("blockedbyclient");
                    return;
                }

                // Continue requests that pass the URL safety check.
                await route.ContinueAsync();
            });

        // Create a page inside the isolated browser context.
        var page = await context.NewPageAsync();

        // Navigate to the policy page with a finite timeout.
        var response = await page.GotoAsync(
            policyUrl,
            new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = _timeoutMs
            });

        // Check cancellation before extracting page content.
        cancellationToken.ThrowIfCancellationRequested();

        // An HTTP error page must not be stored as successfully retrieved policy text.
        if (response is null || !response.Ok)
        {
            throw new HttpRequestException("The policy page returned an unsuccessful response.");
        }

        // Validate the final URL after possible redirects.
        if (!await _isAllowed(page.Url).WaitAsync(cancellationToken))
        {
            throw new HttpRequestException(
                "The final policy URL is not allowed.");
        }

        // Extract visible text from the page body.
        var text =
            (await page.Locator("body").InnerTextAsync()).Trim();

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new HttpRequestException("The policy page contains no readable text.");
        }

        var title = await page.TitleAsync();
        cancellationToken.ThrowIfCancellationRequested();

        // Return the retrieved policy metadata and visible content.
        return new PrivacyPolicy
        {
            ObservationId = observationId,
            FinalUrl = page.Url,
            PageTitle = title,
            Text = text,
            RetrievedAtUtc = DateTimeOffset.UtcNow
        };
    }
}
