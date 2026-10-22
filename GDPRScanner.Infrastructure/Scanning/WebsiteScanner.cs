using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Infrastructure.Security;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning;

// Class collecting information from a scanned webpage
public class WebsiteScanner : IWebsiteScanner
{
    private readonly IPrivacyPolicyLocator _privacyPolicyLocator;
    private readonly IConsentPageScanner _consentScanner;
    private readonly Func<string, Task<bool>> _isAllowed;
    private readonly float _timeoutMs;
    private readonly IRejectPageScanner _rejectScanner;
    private readonly IAcceptPageScanner _acceptPageScanner; 

    public WebsiteScanner(
        IPrivacyPolicyLocator privacyPolicyLocator)
        : this(privacyPolicyLocator, UrlSafetyValidator.IsAllowedAsync)
    {
    }

    // Production receives all scanners through dependency injection
    public WebsiteScanner(
        IPrivacyPolicyLocator privacyPolicyLocator,
        IConsentPageScanner consentScanner,
        IRejectPageScanner rejectScanner,
        IAcceptPageScanner acceptPageScanner)
        : this(
            privacyPolicyLocator,
            UrlSafetyValidator.IsAllowedAsync,
            consentScanner: consentScanner,
            rejectScanner: rejectScanner,
            acceptPageScanner: acceptPageScanner)
    {
    }

    // Only tests can allow their own local server and shorten navigation timeouts.
    internal WebsiteScanner(
        IPrivacyPolicyLocator privacyPolicyLocator,
        Func<string, Task<bool>> isAllowed,
        float timeoutMs = 30_000,
        IConsentPageScanner? consentScanner = null,
        IRejectPageScanner? rejectScanner = null,
        IAcceptPageScanner? acceptPageScanner = null)
    {
        _privacyPolicyLocator = privacyPolicyLocator;
        // Existing tests can keep their local URL validator and use the real detector.
        _consentScanner = consentScanner ?? new ConsentScanner(
            NullLogger<ConsentScanner>.Instance, isAllowed);
        _isAllowed = isAllowed;
        _timeoutMs = timeoutMs;

        // Existing tests can use the real Reject scanner without extra setup.
        _rejectScanner = rejectScanner ?? new RejectPageScanner();
        _acceptPageScanner = acceptPageScanner ?? new AcceptPageScanner();
    }

    // SCAN TASK
    public async Task<WebsiteScanResult> ScanAsync(
        Guid scanId,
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
        return await CollectAsync(scanId, context, url, 
            cancellationToken).WaitAsync(cancellationToken);
    }

    // COLLECT TASK
    private async Task<WebsiteScanResult> CollectAsync(
        Guid scanId, IBrowserContext context, 
        string url, CancellationToken cancellationToken)
    {

        // Allow safe and block unsafe browser requests
        var guard = new BrowserRequestGuard(_isAllowed, _timeoutMs);
        await context.RouteAsync("**/*", guard.HandleAsync);

        // Create a new page within the browser context
        var page = await context.NewPageAsync();

        // ***********************************************************************
        // BEFORE CONSENT
        // ***********************************************************************

        // Initialise the observer to capture network requests and cookies before consent banners appear
        var beforeConsentObserver = new BeforeConsentObserver();
        
        // Start collecting requests BEFORE the first navigation
        beforeConsentObserver.Start(page);

        IReadOnlyCollection<CookieObservation> cookieObservations =
            Array.Empty<CookieObservation>();

        IReadOnlyCollection<NetworkRequestObservation> networkObservations =
            Array.Empty<NetworkRequestObservation>();

        string finalUrl;

        try
        {
            // Navigate once. BeforeConsent and consent detection must describe this same page load.
            var response = await page.GotoAsync(
                url,
                new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.Load,
                    Timeout = _timeoutMs
                });

            cancellationToken.ThrowIfCancellationRequested();
            
            if (response is null || !response.Ok)
                throw new HttpRequestException("The scanned page could not be retrieved.");

            finalUrl = guard.FinalDocumentUrl ?? page.Url;
            if (!await _isAllowed(finalUrl).WaitAsync(cancellationToken))
                throw new InvalidOperationException("The final URL is not allowed.");

            // Finish the first measurement before consent detection or future interactions.
            cookieObservations =
                await beforeConsentObserver.CaptureCookiesAsync(
                    context,
                    cancellationToken);
            networkObservations =
                beforeConsentObserver.GetNetworkObservations();
            // Pass both collections to WebsiteScanResult
        }
        finally
        {
            beforeConsentObserver.Stop(page);
        }

        // Reuse the open page. The detector must not navigate or create a second session.
        // Its Failed result does not discard the policy, cookie or network observations.
        var consentResult = await _consentScanner.ScanPageAsync(
            scanId, page, cancellationToken);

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
                finalUrl,
                candidates);

        // BeforeConsent measurement, consent detection and policy-link collection
        // are complete before any consent interaction takes place.
        
        // ***********************************************************************
        // REJECT AND ACCEPT SCENARIOS 
        // ***********************************************************************

        // Reuse the detected Reject control on the same open page and context.
        var rejectResult = await _rejectScanner.ScanAsync(
            page,
            consentResult, 
            cancellationToken);

        var acceptResult = await _acceptPageScanner.ScanAsync(
            page,
            consentResult,
            cancellationToken);

        // Check cancellation before returning the collected scan data.
        cancellationToken.ThrowIfCancellationRequested();

        // Return the scanned page id, URL, candidates and observations
        //      so the application layer can locate and fetch the policy.
        return new WebsiteScanResult
        {
            ScanId = scanId,
            SourcePageUrl = finalUrl,
            PolicyLinkCandidates = candidates,
            PrivacyPolicyObservation = observation,
            CookieObservations = cookieObservations,
            NetworkRequestObservations = networkObservations,
            ConsentObservation = consentResult.Observation,
            RejectResult = rejectResult,
            AcceptResult = acceptResult
        };
    }
}
