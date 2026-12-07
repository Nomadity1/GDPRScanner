using System.Linq;
using System.Text.RegularExpressions;

using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;

using GDPRScanner.Infrastructure.Diagnostics;
using GDPRScanner.Infrastructure.Security;

using GDPRScanner.Shared.Enums;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

using PolicyDocument = GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy;

namespace GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;

/// <summary>
/// Retrieves visible HTML or extracts text from a text-based policy PDF.
/// Follows one explicit policy-PDF link from a landing page and validates every redirect.
/// Returns the same PolicyDocument model so the analyzer does not need format-specific logic.
/// Image-only PDFs require OCR and are reported as unreadable rather than analyzed as empty text.
/// </summary>
public class PrivacyPolicyFetcher : IPrivacyPolicyFetcher
{
    // Record policy retrieval and cleanup diagnostics in the application logs.
    private readonly ILogger<PrivacyPolicyFetcher> _logger;
    private readonly IScanProgressReporter? _progress;
    private readonly Func<Task<IPlaywright>> _createPlaywright;
    private readonly Func<string, Task<bool>> _isAllowed;
    private readonly float _timeoutMs;

    public PrivacyPolicyFetcher()
        : this(Playwright.CreateAsync, UrlSafetyValidator.IsAllowedAsync)
    {
    }

    // Dependency injection supplies the production logger; the parameterless constructor remains available.
    public PrivacyPolicyFetcher(ILogger<PrivacyPolicyFetcher> logger, IScanProgressReporter? progress = null)
        : this(Playwright.CreateAsync, UrlSafetyValidator.IsAllowedAsync, logger: logger, progress: progress)
    {
    }

    // Tests can supply controlled browser responses without network access.
    internal PrivacyPolicyFetcher(
        Func<Task<IPlaywright>> createPlaywright,
        Func<string, Task<bool>> isAllowed,
        float timeoutMs = 30_000,
        ILogger<PrivacyPolicyFetcher>? logger = null, IScanProgressReporter? progress = null)
    {
        // Tests and older callers can omit logging without needing a real application host.
        _logger = logger ?? NullLogger<PrivacyPolicyFetcher>.Instance;
        _progress = progress;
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

        // This method receives a policy observation ID, so the stage name makes that distinction explicit.
        using var stage = new ScanStage(_logger, observationId, "Policy retrieval (observation ID)");
        try
        {
            // Own the policy browser in a session that also cleans up when retrieval is cancelled.
            return await PlaywrightSession.RunAsync(
                _createPlaywright,
                async browser =>
                {
                    await using var context = await browser.NewContextAsync(new()
                    {
                        ServiceWorkers = ServiceWorkerPolicy.Block
                    });
                    context.SetDefaultTimeout(_timeoutMs);
                    return await ReadPolicyAsync(context, observationId, policyUrl, cancellationToken);
                },
                _logger, observationId, cancellationToken, progress: _progress,
                startupPhase: ScanPhase.StartingPolicyBrowser);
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

        await (_progress?.ReportAsync(ScanPhase.RetrievingPolicy, cancellationToken) ?? Task.CompletedTask);
        // Inspect every browser request made by the policy page.
        // Policy requests share the scan cancellation token and include their observation ID in diagnostics.
        var guard = new BrowserRequestGuard(_isAllowed, _timeoutMs, capturePolicyPdf: true, logger: _logger, cancellationToken: cancellationToken, scanId: observationId);
        // Stop waiting if the scan is cancelled; the owning session closes any pending browser work.
        await context.RouteAsync("**/*", guard.HandleAsync).WaitAsync(cancellationToken);

        // Create a page inside the isolated browser context.
        var page = await context.NewPageAsync().WaitAsync(cancellationToken);

        using var pageDiagnostics = new PlaywrightPageDiagnostics(
            _logger, observationId, "Policy retrieval (observation ID)", cancellationToken);
        pageDiagnostics.Watch(page);

        // Navigate to the policy page with a finite timeout.
        var response = await page.GotoAsync(
            policyUrl,
            new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = _timeoutMs
            }).WaitAsync(cancellationToken);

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

        // Replace variable to allow for expanding sections
        //var text = (await page.Locator("body").InnerTextAsync()).Trim();

        // Read normally visible page text
        var visibleText = await page.Locator("body")
            .InnerTextAsync()
            .WaitAsync(cancellationToken);

        // Read text inside collapsed accordion sections directly from the DOM
        // textContent includes text even when the section is visually hidden
        var collapsedSectionTexts = await page.Locator("div.env-collapse")
            .EvaluateAllAsync<string[]>(
                "elements => elements.map(element => element.textContent || '')")
            .WaitAsync(cancellationToken);

        // Combine both sources for the policy analysis
        var text = string.Join(
            Environment.NewLine,
            new[] { visibleText }.Concat(collapsedSectionTexts))
            .Trim();

        // Logger for manual test
        _logger.LogInformation(
            "Policy retrieval: navigation completed for {Url}",
            page.Url);

        // Logger for manual test
        //_logger.LogInformation(
        //    "Policy retrieval: accordion expansion completed");

        // Extract the visible text after expansion
        //var text = (await page.Locator("body")
        //    .InnerTextAsync()
        //    .WaitAsync(cancellationToken))
        //    .Trim();

        // Logger for manual test
        //_logger.LogInformation(
        //    "Policy retrieval: extracted {CharacterCount} characters",
        //    text.Length);

        // A full HTML policy can also link to supplementary policies or downloadable copies.
        // Only look for a PDF when the HTML lacks substantial policy text. This is a retrieval
        // heuristic, not an assessment of whether the information meets legal requirements.
        if (!HasSubstantialPolicyText(text))
        {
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
        }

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

    private static bool HasSubstantialPolicyText(string text)
    {
        // Require both length and two different policy topics so a short landing page or
        // a navigation menu still follows its linked PDF. Support Swedish and English.
        if (text.Length < 500)
            return false;

        string[] topics =
        [
            @"personuppgiftsansvarig|data controller",
            @"rättslig grund|legal basis|lawful basis",
            @"lagringstid|sparar.{0,60}personuppgifter|retention|retain.{0,60}personal data",
            @"dina rättigheter|rätt att.{0,60}(radera|rättelse|begära)|your rights|right to.{0,60}(access|erasure|rectification)"
        ];
        return topics.Count(pattern => Regex.IsMatch(text, pattern,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1))) >= 2;
    }
}
