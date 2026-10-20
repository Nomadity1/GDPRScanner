using PolicyDocument = GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Infrastructure.Security;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;

/// <summary>
/// Retrieves visible HTML or extracts text from a text-based policy PDF.
/// Follows one explicit policy-PDF link from a landing page and validates every redirect.
/// Returns the same PolicyDocument model so the analyzer does not need format-specific logic.
/// Image-only PDFs require OCR and are reported as unreadable rather than analyzed as empty text.
/// </summary>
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

    public async Task<PolicyDocument> FetchAsync(
        Guid observationId,
        string policyUrl,
        CancellationToken cancellationToken = default)
    {
        // Stop immediately if the operation has already been cancelled.
        cancellationToken.ThrowIfCancellationRequested();

        // Validate the requested URL before opening a browser.
        if (!await _isAllowed(policyUrl).WaitAsync(cancellationToken))
        {
            throw new HttpRequestException(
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

    private async Task<PolicyDocument> ReadPolicyAsync(
        IBrowserContext context,
        Guid observationId,
        string policyUrl,
        CancellationToken cancellationToken,
        bool requirePdf = false)
    {

        // Inspect every browser request made by the policy page.
        var guard = new BrowserRequestGuard(_isAllowed, _timeoutMs, capturePolicyPdf: true);
        await context.RouteAsync("**/*", guard.HandleAsync);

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

        var finalUrl = guard.FinalDocumentUrl ?? page.Url;

        // Validate the final URL after possible redirects.
        if (!await _isAllowed(finalUrl).WaitAsync(cancellationToken))
        {
            throw new HttpRequestException(
                "The final policy URL is not allowed.");
        }

        if (guard.PolicyPdfError is not null)
            throw new HttpRequestException(guard.PolicyPdfError);

        if (guard.PolicyPdfBytes is not null)
            return PdfPolicyTextExtractor.Extract(
                guard.PolicyPdfBytes, observationId, finalUrl, cancellationToken);

        if (requirePdf)
            throw new HttpRequestException("The linked policy document did not return application/pdf.");

        // A policy landing page can link to the actual PDF instead of containing policy text.
        // Resolve browser hrefs so relative links respect redirects and the document's base URL.
        var pdfLinks = await page.Locator("a[href]").EvaluateAllAsync<string[]>(
            """
            elements => elements.filter(element => {
                try {
                    const url = new URL(element.href);
                    return url.pathname.toLowerCase().endsWith('.pdf') &&
                        /integritet|privacy|personuppgift|dataskydd|data.?protection/i.test(
                            `${element.innerText || ''} ${url.pathname}`);
                } catch { return false; }
            }).map(element => element.href)
            """);
        var distinctLinks = pdfLinks.Distinct(StringComparer.Ordinal).ToArray();
        if (distinctLinks.Length > 1)
            throw new HttpRequestException("Multiple policy PDFs were found. Manual selection is required.");
        if (distinctLinks.Length == 1)
        {
            var pdfUrl = distinctLinks[0];
            if (!await _isAllowed(pdfUrl).WaitAsync(cancellationToken))
                throw new HttpRequestException("The linked policy PDF URL is not allowed.");

            // The second call must be a PDF; do not recursively crawl further landing pages.
            return await ReadPolicyAsync(context, observationId, pdfUrl, cancellationToken, requirePdf: true);
        }

        // Extract visible text when this is an HTML policy without a linked PDF.
        var text =
            (await page.Locator("body").InnerTextAsync()).Trim();

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new HttpRequestException("The policy page contains no readable text.");
        }

        var title = await page.TitleAsync();
        cancellationToken.ThrowIfCancellationRequested();

        // Return the retrieved policy metadata and visible content.
        return new PolicyDocument
        {
            ObservationId = observationId,
            FinalUrl = finalUrl,
            PageTitle = title,
            Text = text,
            RetrievedAtUtc = DateTimeOffset.UtcNow
        };
    }
}
