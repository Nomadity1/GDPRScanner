using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Abstractions.Forms;
// Provides stage timing and shared browser lifetime/cleanup handling.
using GDPRScanner.Infrastructure.Diagnostics;
using GDPRScanner.Infrastructure.Domains;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Infrastructure.Scanning.Cookies;
using GDPRScanner.Infrastructure.Scanning.Forms;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Security;
using GDPRScanner.Infrastructure.Workers;
using Microsoft.Extensions.Options;
using GDPRScanner.Shared.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;
using UglyToad.PdfPig.Tokens;

namespace GDPRScanner.Infrastructure.Scanning;

// Class collecting information from a scanned webpage
public class WebsiteScanner : IWebsiteScanner
{
    private static readonly TimeSpan NoChoiceFollowUpDelay = TimeSpan.FromSeconds(2);

    // Crawl constants for FORM scanning 
    private const int MaxFormPages = 10; 
    private const int MaxDiscoveredLinksPerPage = 30; 

    private const float FormElementsTimeoutMs = 1500; 

    // Write stage and navigation diagnostics so a slow scan can be traced in Azure logs.
    private readonly ILogger<WebsiteScanner> _logger;
    private readonly IScanProgressReporter? _progress;
    private readonly IPrivacyPolicyLocator _privacyPolicyLocator;
    private readonly IConsentPageScanner _consentScanner;
    private readonly Func<string, Task<bool>> _isAllowed;
    private readonly float _timeoutMs;
    private readonly IRejectPageScanner _rejectScanner;
    private readonly IAcceptPageScanner _acceptPageScanner;
    private readonly ICookiePartyClassifier _cookiePartyClassifier;
    private readonly INetworkPartyClassifier _networkPartyClassifier;
    private readonly IPlaywrightFormScanner? _playwrightFormScanner;
    private readonly TimeSpan _formBudget;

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
        IAcceptPageScanner acceptPageScanner,
        ICookiePartyClassifier cookiePartyClassifier,
        INetworkPartyClassifier networkPartyClassifier,
        IPlaywrightFormScanner playwrightFormScanner,
        ILogger<WebsiteScanner>? logger = null, IScanProgressReporter? progress = null,
        IOptions<ScanWorkerOptions>? options = null)
        : this(
            privacyPolicyLocator,
            UrlSafetyValidator.IsAllowedAsync,
            consentScanner: consentScanner,
            rejectScanner: rejectScanner,
            acceptPageScanner: acceptPageScanner, logger: logger, progress: progress,
            cookiePartyClassifier: cookiePartyClassifier, networkPartyClassifier: networkPartyClassifier,
            playwrightFormScanner: playwrightFormScanner,
            formBudget: TimeSpan.FromSeconds((options?.Value ?? new ScanWorkerOptions()).FormTimeoutSeconds))
    {
    }

    // Only tests can allow their own local server and shorten navigation timeouts.
    internal WebsiteScanner(
        IPrivacyPolicyLocator privacyPolicyLocator,
        Func<string, Task<bool>> isAllowed,
        float timeoutMs = 30_000,
        IConsentPageScanner? consentScanner = null,
        IRejectPageScanner? rejectScanner = null,
        IAcceptPageScanner? acceptPageScanner = null,
        ILogger<WebsiteScanner>? logger = null, IScanProgressReporter? progress = null,
        ICookiePartyClassifier? cookiePartyClassifier = null,
        INetworkPartyClassifier? networkPartyClassifier = null,
        IPlaywrightFormScanner? playwrightFormScanner = null, TimeSpan? formBudget = null)
    {
        // Allow existing callers/tests without a logger; production supplies one through dependency injection.
        _logger = logger ?? NullLogger<WebsiteScanner>.Instance;
        _progress = progress;
        _privacyPolicyLocator = privacyPolicyLocator;
        // Existing tests can keep their local URL validator and use the real detector.
        _consentScanner = consentScanner ?? new ConsentScanner(
            NullLogger<ConsentScanner>.Instance, isAllowed);
        _playwrightFormScanner = playwrightFormScanner;
        _formBudget = formBudget ?? TimeSpan.FromSeconds(30);
        _isAllowed = isAllowed;
        _timeoutMs = timeoutMs;

        // Production supplies the shared classifier through DI. Direct test callers use the same offline rules.
        var domainClassifier = new DomainPartyClassifier(new PublicSuffixDomainResolver());
        _cookiePartyClassifier = cookiePartyClassifier ?? new CookiePartyClassifier(domainClassifier);
        _networkPartyClassifier = networkPartyClassifier ?? new NetworkPartyClassifier(domainClassifier);
        _rejectScanner = rejectScanner ?? new RejectPageScanner(_cookiePartyClassifier, _networkPartyClassifier);
        _acceptPageScanner = acceptPageScanner ?? new AcceptPageScanner(_cookiePartyClassifier, _networkPartyClassifier);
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

        // Give the shared session ownership of the browser so cancellation also triggers cleanup.
        return await PlaywrightSession.RunAsync(
            Playwright.CreateAsync,
            browser => CollectAsync(scanId, browser, url, cancellationToken),
            _logger, scanId, cancellationToken, progress: _progress);
    }

    // COLLECT TASK
    private async Task<WebsiteScanResult> CollectAsync(
        Guid scanId, IBrowser browser,
        string url, CancellationToken cancellationToken) // --------------BROWSER replaced CONTEXT
    {

        // ***********************************************************************
        // BEFORE CONSENT
        // ***********************************************************************

        IReadOnlyCollection<CookieObservation> cookieObservations;
        var beforeChoiceCookieSnapshotCount = 1;
        IReadOnlyCollection<NetworkRequestObservation> networkObservations;
        ConsentObservation consentObservation;
        PrivacyPolicyLinkCandidate[] candidates;
        PrivacyPolicyObservation policyObservation;
        IReadOnlyList<FormObservation> formObservations = Array.Empty<FormObservation>();
        IReadOnlyList<BookingObservation> bookingObservations = [];
        var formStatus = FormScanStatus.NotAttempted;
        string finalUrl;

        await ReportPhaseAsync(ScanPhase.Baseline, cancellationToken);
        // Measure baseline work, including leaving its isolated context, before starting other scenarios.
        using (new ScanStage(_logger, scanId, "Baseline and consent detection"))
        await using (var baselineContext =
            await CreateContextAsync(browser, scanId, cancellationToken))
        {
            var page = await baselineContext.NewPageAsync()
                .WaitAsync(cancellationToken);

            using var pageDiagnostics = new PlaywrightPageDiagnostics(_logger, scanId, "Baseline", cancellationToken);
            pageDiagnostics.Watch(page);

            var observer = new BeforeConsentObserver(_cookiePartyClassifier, _networkPartyClassifier);
            observer.Start(page);

            try
            {
                var response = await page.GotoAsync(
                    url,
                    new PageGotoOptions
                    {
                        WaitUntil = WaitUntilState.Load,
                        Timeout = _timeoutMs
                    })
                    .WaitAsync(cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                if (response is null)
                    throw new HttpRequestException("The scanned page returned no HTTP response.");

                if (!response.Ok)
                {
                    // Carry the status as structured exception data so the worker can explain the failure.
                    // Do not include the response body: it may contain site-specific or sensitive details.
                    throw new HttpRequestException(
                        $"The scanned page returned HTTP {response.Status}.", null,
                        (System.Net.HttpStatusCode)response.Status);
                }

                finalUrl = BrowserRequestGuard.GetFinalMainPageUrl(page);

                if (!await _isAllowed(finalUrl).WaitAsync(cancellationToken))
                {
                    throw new InvalidOperationException(
                        "The final URL is not allowed.");
                }

                cookieObservations =
                    await observer.CaptureCookiesAsync(
                        baselineContext,
                        finalUrl,
                        cancellationToken);

                networkObservations = observer.GetNetworkObservations(finalUrl);

                await ReportPhaseAsync(ScanPhase.ConsentDetection, cancellationToken);
                var baselineConsent = await _consentScanner.ScanPageAsync(scanId, page, cancellationToken);
                consentObservation = baselineConsent.Observation;

                if (consentObservation is { DetectionStatus: ConsentDetectionStatus.Detected, PassiveConsentWordingDetected: true })
                {
                    // Keep the first snapshot so a cookie that disappears during the visit still counts.
                    // Read again after banner detection and after a short wait without touching the page.
                    var afterDetection = await observer.CaptureCookiesAsync(baselineContext, finalUrl, cancellationToken);
                    await Task.Delay(NoChoiceFollowUpDelay, cancellationToken);
                    var afterWait = await observer.CaptureCookiesAsync(baselineContext, finalUrl, cancellationToken);
                    cookieObservations = cookieObservations
                        .Concat(afterDetection)
                        .Concat(afterWait)
                        .DistinctBy(ConsentObservationIdentity.CookieKey)
                        .ToArray();
                    beforeChoiceCookieSnapshotCount = 3;
                    networkObservations = observer.GetNetworkObservations(finalUrl);
                }
                else if (consentObservation.DetectionStatus == ConsentDetectionStatus.NotDetected)
                {
                    // A missing banner does not mean cookies are absent. Read again after the
                    // detection window without interacting, preserving cookies from the initial read.
                    var afterDetection = await observer.CaptureCookiesAsync(baselineContext, finalUrl, cancellationToken);
                    cookieObservations = cookieObservations
                        .Concat(afterDetection)
                        .DistinctBy(ConsentObservationIdentity.CookieKey)
                        .ToArray();
                    beforeChoiceCookieSnapshotCount = 2;
                    networkObservations = observer.GetNetworkObservations(finalUrl);
                }
            }
            finally
            {
                observer.Stop(page);
            }

            await ReportPhaseAsync(ScanPhase.PolicyLinkDetection, cancellationToken);
            // Footer links may render after navigation or a temporary browser-access check.
            (candidates, policyObservation) = await new PrivacyPolicyLinkDiscovery(_privacyPolicyLocator)
                .FindAsync(page, scanId, finalUrl, cancellationToken);
            _logger.LogInformation("Scan {ScanId}: privacy-policy link search finished with {DetectionStatus}.",
                scanId, policyObservation.DetectionStatus);

            // ***********************************************************************
            // FORM SCANNING
            // ***********************************************************************

            if (_playwrightFormScanner is not null)
            {
                await ReportPhaseAsync(ScanPhase.ScanningForms, cancellationToken);
                using var formStage = new ScanStage(_logger, scanId, "Form discovery across pages");
                var search = await RunFormSearchAsync(browser, scanId, finalUrl, cancellationToken);
                formObservations = search.Observations.Forms;
                bookingObservations = search.Observations.Bookings;
                formStatus = search.Status;
            }

            // ***********************************************************************
            // REJECT AND ACCEPT SCENARIOS 
            // ***********************************************************************
            // REJECT: a new context means baseline cookies/storage are not reused.
            var rejectResult = await RunRejectScenarioAsync(
                browser,
                scanId,
                url,
                cancellationToken);

            // ACCEPT: another fresh context, independent of Reject.
            var acceptResult = await RunAcceptScenarioAsync(
                browser,
                scanId,
                url,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            return new WebsiteScanResult
            {
                ScanId = scanId,
                SourcePageUrl = finalUrl,
                PolicyLinkCandidates = candidates,
                PrivacyPolicyObservation = policyObservation,
                // Reuse the baseline links without navigating away from the scanned page.
                CookieInformationObservation = new CookieInformationLocator().Locate(finalUrl, candidates),
                CookieObservations = cookieObservations,
                BeforeChoiceCookieSnapshotCount = beforeChoiceCookieSnapshotCount,
                NetworkRequestObservations = networkObservations,
                ConsentObservation = consentObservation,
                RejectResult = rejectResult,
                AcceptResult = acceptResult,
                FormObservations = formObservations,
                BookingObservations = bookingObservations,
                FormStatus = formStatus
            };
        }
    }

    private Task ReportPhaseAsync(ScanPhase phase, CancellationToken token) =>
        _progress?.ReportAsync(phase, token) ?? Task.CompletedTask;

    // HELPER METHODS

    // Isolate the form deadline and browser context from baseline and consent measurements.
    private sealed record FormSearchObservations(IReadOnlyList<FormObservation> Forms, IReadOnlyList<BookingObservation> Bookings);

    private async Task<(FormSearchObservations Observations, FormScanStatus Status)> RunFormSearchAsync(
        IBrowser browser, Guid scanId, string pageUrl, CancellationToken scanToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(scanToken);
        deadline.CancelAfter(_formBudget);
        IBrowserContext? context = null;
        Task<FormSearchObservations>? operation = null;
        try
        {
            context = await CreateContextAsync(browser, scanId, deadline.Token);
            var page = await context.NewPageAsync().WaitAsync(deadline.Token);
            operation = CollectFormObservationsAcrossPagesAsync(scanId, page, pageUrl, deadline.Token);
            var observations = await operation.WaitAsync(deadline.Token);
            return (observations, FormScanStatus.Completed);
        }
        catch (OperationCanceledException) when (!scanToken.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            _logger.LogWarning("Scan {ScanId}: form search exceeded its {BudgetSeconds} second budget. Other checks will continue.",
                scanId, _formBudget.TotalSeconds);
            return (new([], []), FormScanStatus.TimedOut);
        }
        catch (Exception error) when (!scanToken.IsCancellationRequested &&
            error is PlaywrightException or TimeoutException or HttpRequestException)
        {
            _logger.LogWarning(error, "Scan {ScanId}: form search could not finish. Other checks will continue.", scanId);
            return (new([], []), FormScanStatus.Failed);
        }
        finally
        {
            // Stop pending form operations before starting another scenario.
            await deadline.CancelAsync();
            if (context is not null)
            {
                try { await context.CloseAsync().WaitAsync(TimeSpan.FromSeconds(5)); }
                catch (Exception error)
                {
                    throw new ScanCleanupException("The form browser context could not be closed safely.", error);
                }
            }
            if (operation is not null)
            {
                try { await operation.WaitAsync(TimeSpan.FromSeconds(3)); }
                catch (TimeoutException) when (!operation.IsCompleted)
                {
                    _ = operation.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
                        TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                    throw new ScanCleanupException("Form work did not stop after its browser context closed.");
                }
                catch when (operation.IsCompleted) { /* Closing a context can cancel pending browser calls. */ }
            }
        }
    }

    // FORM helper method
    private async Task<FormSearchObservations> CollectFormObservationsAcrossPagesAsync(
            Guid scanId,
            IPage page,
            string pageUrl,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (string.IsNullOrWhiteSpace(pageUrl))
            throw new ArgumentException(
                "Page URL cannot be null or empty.",
                nameof(pageUrl));

        cancellationToken.ThrowIfCancellationRequested();

        if (_playwrightFormScanner is null)
            return new([], []);

        var startUri = new Uri(pageUrl);
        var preferredLanguage = FormPageLanguages.FromUrl(startUri);
        if (preferredLanguage == FormPageLanguage.Unspecified) preferredLanguage = FormPageLanguage.Swedish;
        var fallbackLanguage = preferredLanguage == FormPageLanguage.Swedish
            ? FormPageLanguage.English : FormPageLanguage.Swedish;
        var pending = new Queue<(string Url, FormPageLanguage Language)>();
        var fallbackPending = new Queue<(string Url, FormPageLanguage Language)>();
        var preferredPendingSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pendingSet = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var visited = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var observations = new List<FormObservation>();
        var fallbackObservations = new List<FormObservation>();
        var bookings = new List<BookingObservation>();
        var fallbackBookings = new List<BookingObservation>();
        var hasPreferredForms = false;
        var navigationLabels = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var observedPages = new Dictionary<string, IReadOnlyList<FormObservation>>(StringComparer.OrdinalIgnoreCase);

        // Start with the already loaded baseline page.
        pending.Enqueue((startUri.AbsoluteUri, preferredLanguage));
        pendingSet.Add(startUri.AbsoluteUri);
        preferredPendingSet.Add(startUri.AbsoluteUri);

        while ((pending.Count > 0 || (!hasPreferredForms && fallbackPending.Count > 0))
            && visited.Count < MaxFormPages)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Reserve the last slot for a known fallback when the preferred search found no forms.
            var usePreferred = pending.Count > 0
                && (hasPreferredForms || fallbackPending.Count == 0 || visited.Count < MaxFormPages - 1);
            var current = usePreferred ? pending.Dequeue() : fallbackPending.Dequeue();
            var currentUrl = current.Url;
            pendingSet.Remove(currentUrl);
            preferredPendingSet.Remove(currentUrl);

            if (!visited.Add(currentUrl))
                continue;

            if (!Uri.TryCreate(currentUrl, UriKind.Absolute, out var currentUri))
                continue;

            if (!IsSameOrigin(startUri, currentUri))
                continue;

            // The baseline page is already loaded. Reuse its DOM instead
            // of navigating to the same URL a second time.
            var isAlreadyLoaded =
                string.Equals(
                    page.Url,
                    currentUri.AbsoluteUri,
                    StringComparison.OrdinalIgnoreCase);

            if (!isAlreadyLoaded)
            {
                try
                {
                    var response = await page.GotoAsync(
                        currentUri.AbsoluteUri,
                        new PageGotoOptions
                        {
                            WaitUntil = WaitUntilState.DOMContentLoaded,
                            Timeout = _timeoutMs
                        })
                        .WaitAsync(cancellationToken);

                    cancellationToken.ThrowIfCancellationRequested();

                    if (response is null || !response.Ok)
                        continue;
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (PlaywrightException)
                {
                    // A failed page should not prevent scanning other pages.
                    continue;
                }
                catch (TimeoutException)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    continue;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Use the actual URL after navigation, including redirects.
            if (!Uri.TryCreate(page.Url, UriKind.Absolute, out var actualUri))
                continue;

            if (!IsSameOrigin(startUri, actualUri))
                continue;

            var documentLanguage = await page.EvaluateAsync<string>("document.documentElement.lang || ''")
                .WaitAsync(cancellationToken);
            var actualLanguage = FormPageLanguages.Resolve(actualUri, documentLanguage, current.Language);

            await WaitForDynamicFormContentAsync(
                page,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            // Scan forms on the currently loaded page.
            IReadOnlyList<FormObservation> pageObservations = actualLanguage == fallbackLanguage && hasPreferredForms
                ? Array.Empty<FormObservation>()
                : await _playwrightFormScanner.ScanPageAsync(
                    scanId, page, actualUri.AbsoluteUri, cancellationToken);

            var pageBookings = actualLanguage == fallbackLanguage && hasPreferredForms
                ? [] : await ExternalFormServiceDiscovery.ObserveAsync(scanId, page, actualUri.AbsoluteUri, pageObservations, cancellationToken);
            var languageCode = actualLanguage == FormPageLanguage.Swedish ? "sv" : "en";
            foreach (var form in pageObservations) form.PageLanguage = languageCode;
            foreach (var booking in pageBookings) booking.PageLanguage = languageCode;
            if (actualLanguage == fallbackLanguage)
            {
                fallbackObservations.AddRange(pageObservations);
                fallbackBookings.AddRange(pageBookings);
            }
            else
            {
                observations.AddRange(pageObservations);
                bookings.AddRange(pageBookings);
                hasPreferredForms |= pageObservations.Any(form => !form.IsStandalone) || pageBookings.Count > 0;
            }
            observedPages[currentUrl] = pageObservations;

            cancellationToken.ThrowIfCancellationRequested();

            // Discover internal links for subsequent pages.
            var links = await page.Locator("a[href],link[rel~='alternate'][hreflang][href]")
                .EvaluateAllAsync<FormNavigationLink[]>(
                    """
                elements => elements
                    .map(element => ({
                        Href: element.getAttribute('href'),
                        LanguageHint: element.getAttribute('hreflang'),
                        Text: element.getClientRects().length && getComputedStyle(element).visibility !== 'hidden'
                            ? (element.innerText || element.getAttribute('aria-label') || '').replace(/\s+/g, ' ').trim().slice(0, 160)
                            : ''
                    }))
                    .filter(link => link.Href && link.Href.trim().length > 0)
                """)
                .WaitAsync(cancellationToken);

            var candidates = new List<(string Url, FormPageLanguage Language)>();

            foreach (var link in links)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!Uri.TryCreate(actualUri, link.Href, out var nextUri))
                    continue;

                if (nextUri.Scheme != Uri.UriSchemeHttp &&
                    nextUri.Scheme != Uri.UriSchemeHttps)
                {
                    continue;
                }

                if (!IsSameOrigin(startUri, nextUri))
                    continue;

                // Remove fragments so /contact#form and /contact
                // are treated as the same page.
                var normalizedUri = NormalizePageUri(nextUri);

                var normalizedUrl = normalizedUri.AbsoluteUri;
                var language = FormPageLanguages.Resolve(normalizedUri, link.LanguageHint, actualLanguage);
                if (!string.IsNullOrWhiteSpace(link.Text))
                {
                    if (!navigationLabels.TryGetValue(normalizedUrl, out var labels))
                        navigationLabels[normalizedUrl] = labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (labels.Count < 8) labels.Add(link.Text);
                }

                if (visited.Contains(normalizedUrl)
                    || (language == fallbackLanguage ? pendingSet.Contains(normalizedUrl) : preferredPendingSet.Contains(normalizedUrl)))
                    continue;
                candidates.Add((normalizedUrl, language));
            }
            // Prefer same-language links regardless of DOM order, while keeping a fallback candidate.
            var available = candidates.OrderBy(candidate => candidate.Language == fallbackLanguage ? 1 : 0)
                .DistinctBy(candidate => candidate.Url, StringComparer.OrdinalIgnoreCase).ToArray();
            var alternative = available.Where(candidate => candidate.Language == fallbackLanguage).ToArray();
            var sameLanguage = available.Where(candidate => candidate.Language != fallbackLanguage)
                .Take(MaxDiscoveredLinksPerPage - (alternative.Length > 0 ? 1 : 0)).ToArray();
            foreach (var candidate in sameLanguage.Concat(alternative.Take(MaxDiscoveredLinksPerPage - sameLanguage.Length)))
            {
                if (candidate.Language == fallbackLanguage) fallbackPending.Enqueue(candidate);
                else { pending.Enqueue(candidate); preferredPendingSet.Add(candidate.Url); }
                pendingSet.Add(candidate.Url);
            }
        }

        foreach (var (url, pageForms) in observedPages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (navigationLabels.TryGetValue(url, out var labels))
                FormIdentityScanner.ApplyNavigationHints(pageForms, labels);
        }
        // A booking route is also a preferred-language result; standalone fields alone are not.
        if (hasPreferredForms) return new(observations, ExternalFormServiceDiscovery.Merge(bookings));
        if (fallbackObservations.Any(form => !form.IsStandalone) || fallbackBookings.Count > 0)
        {
            foreach (var form in fallbackObservations)
                form.LanguageFallbackFrom = preferredLanguage == FormPageLanguage.Swedish ? "sv" : "en";
            foreach (var booking in fallbackBookings)
                booking.LanguageFallbackFrom = preferredLanguage == FormPageLanguage.Swedish ? "sv" : "en";
            return new(fallbackObservations, ExternalFormServiceDiscovery.Merge(fallbackBookings));
        }
        return new(observations.Concat(fallbackObservations).ToArray(), []);
    }

    private sealed class FormNavigationLink
    {
        public string Href { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public string? LanguageHint { get; set; }
    }

    private static bool IsSameOrigin(Uri baseUri, Uri candidateUri)
    {
        return string.Equals(
                   baseUri.Scheme,
                   candidateUri.Scheme,
                   StringComparison.OrdinalIgnoreCase)
               &&
               string.Equals(
                   baseUri.Host,
                   candidateUri.Host,
                   StringComparison.OrdinalIgnoreCase)
               &&
               baseUri.Port == candidateUri.Port;
    }

    private static Uri NormalizePageUri(Uri uri)
    {
        var builder = new UriBuilder(uri)
        {
            Fragment = string.Empty
        };

        return builder.Uri;
    }

    private static async Task WaitForDynamicFormContentAsync(
        IPage page,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Wait for relevant DOM elements; analytics and other background requests can remain active.
        try
        {
            // A generic input (e.g. a hidden technical field) is not evidence that configured
            // form widgets have finished rendering. Stay within the existing per-page wait.
            await using var configuredFormsReady = await page.WaitForFunctionAsync(
                """
                () => [...document.querySelectorAll('[data-sqsp-block="form"],.sqs-block-form')].every(block => {
                    if (block.querySelector('form')) return true;
                    let configured = false;
                    for (const script of block.querySelectorAll('script[type="application/json"]')) {
                        try {
                            const data = JSON.parse(script.textContent);
                            if (data?.useLightbox === true) return true;
                            if (Array.isArray(data?.formFields)) configured = true;
                        } catch { /* Not a form configuration. */ }
                    }
                    return !configured;
                })
                """, options: new PageWaitForFunctionOptions { Timeout = FormElementsTimeoutMs })
                .WaitAsync(cancellationToken);
            await page.Locator("form, input, textarea, select")
                .First
                .WaitForAsync(
                    new LocatorWaitForOptions
                    {
                        State = WaitForSelectorState.Attached,
                        Timeout = FormElementsTimeoutMs
                    })
                .WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (PlaywrightException)
        {
            // The page may legitimately contain no forms.
        }
        catch (TimeoutException)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
    }


    private async Task<IBrowserContext> CreateContextAsync(
        IBrowser browser,
        Guid scanId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var context = await browser.NewContextAsync(
            new BrowserNewContextOptions
            {
                ServiceWorkers = ServiceWorkerPolicy.Block
            })
            .WaitAsync(cancellationToken);

        // Individual Playwright calls have a timeout as well as the shared scan cancellation budget.
        context.SetDefaultTimeout(_timeoutMs);

        try
        {
            // Pass the scan token and ID into request handling so requests can stop and errors can be traced.
            var guard = new BrowserRequestGuard(_isAllowed, _timeoutMs, logger: _logger, cancellationToken: cancellationToken, scanId: scanId);

            await context.RouteAsync("**/*", guard.HandleAsync)
                .WaitAsync(cancellationToken);

            return context;
        }
        catch
        {
            // If setup fails, close the context; the outer session also bounds browser cleanup.
            await context.CloseAsync();
            throw;
        }
    }

    private async Task<IPage> OpenScenarioPageAsync(
        IBrowserContext context,
        string url,
        Action<IPage> observePage,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var page = await context.NewPageAsync()
            .WaitAsync(cancellationToken);

        observePage(page);
        var response = await page.GotoAsync(
            url,
            new PageGotoOptions
            {
                WaitUntil = WaitUntilState.Load,
                Timeout = _timeoutMs
            })
            .WaitAsync(cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        if (response is null || !response.Ok)
        {
            throw new HttpRequestException(
                "The scenario page could not be retrieved.");
        }

        if (!await _isAllowed(page.Url).WaitAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The final URL is not allowed.");
        }

        return page;
    }

    private async Task<RejectScanResult> RunRejectScenarioAsync(
        IBrowser browser,
        Guid scanId,
        string url,
        CancellationToken cancellationToken)
    {
        // Record how long Reject takes, including failures or cancellation.
        await ReportPhaseAsync(ScanPhase.Reject, cancellationToken);
        using var stage = new ScanStage(_logger, scanId, "Reject scenario" );
        try
        {
            await using var context = await CreateContextAsync(
                browser, scanId, cancellationToken);

            using var pageDiagnostics = new PlaywrightPageDiagnostics(_logger, scanId, "Reject", cancellationToken);
            var page = await OpenScenarioPageAsync(
                context, url, pageDiagnostics.Watch, cancellationToken);

            var consentResult = await _consentScanner.ScanPageAsync(
                scanId, page, cancellationToken);

            return await _rejectScanner.ScanAsync(
                page, consentResult, cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
            when (exception is PlaywrightException
                or TimeoutException
                or HttpRequestException
                or InvalidOperationException)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return new RejectScanResult
            {
                Status = RejectScenarioStatus.InteractionFailed,
                ErrorMessage = "The Reject scenario could not be completed."
            };
        }
    }

    private async Task<AcceptScanResult> RunAcceptScenarioAsync(
        IBrowser browser,
        Guid scanId,
        string url,
        CancellationToken cancellationToken)
    {
        // Record how long Accept takes, including failures or cancellation.
        await ReportPhaseAsync(ScanPhase.Accept, cancellationToken);
        using var stage = new ScanStage(_logger, scanId, "Accept scenario" );
        try
        {
            await using var context = await CreateContextAsync(
                browser, scanId, cancellationToken);

            using var pageDiagnostics = new PlaywrightPageDiagnostics(_logger, scanId, "Accept", cancellationToken);
            var page = await OpenScenarioPageAsync(
                context, url, pageDiagnostics.Watch, cancellationToken);

            var consentResult = await _consentScanner.ScanPageAsync(
                scanId, page, cancellationToken);

            return await _acceptPageScanner.ScanAsync(
                page, consentResult, cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
            when (exception is PlaywrightException
                or TimeoutException
                or HttpRequestException
                or InvalidOperationException)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return new AcceptScanResult
            {
                Status = AcceptScenarioStatus.InteractionFailed,
                ErrorMessage = "The Accept scenario could not be completed."
            };
        }
    }
}
