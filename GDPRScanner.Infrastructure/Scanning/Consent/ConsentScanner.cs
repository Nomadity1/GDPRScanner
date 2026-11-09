using System.Diagnostics;
using System.Text.RegularExpressions;

using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;

using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Enums.Consent;

using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Security;

using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Consent;

public sealed class ConsentScanner : IConsentScanner, IConsentPageScanner
{
    // Possible banner containers.
    // Matches must also be visible and contain consent-related text.
    private const string BannerSelector =
        "#onetrust-banner-sdk, " +
        "#CybotCookiebotDialog, " +
        ".didomi-popup-container, " +
        "dialog, [role='alertdialog'], [aria-modal='true'], " +
        "[role='dialog'], " +
        "[id*='cookie' i], " +
        "[class*='cookie' i], " +
        "[id*='consent' i], " +
        "[class*='consent' i]";

    // Common Swedish and English consent-related words.
    private static readonly Regex ConsentTextPattern = new(
        @"\b(cookies?|kakor|samtycke|consent)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Common Swedish and English Accept button names.
    private static readonly Regex AcceptTextPattern = new(
        @"^\s*(" +
        // Match "Accept cookies" as well as "Accept all cookies" in English banners.
        @"accept( all)?( cookies)?|" +
        @"allow all( cookies)?|" +
        @"agree|i agree|" +
        // Swedish consent wording used by banners such as Telia's. Keep detection and click verification aligned.
        @"jag godkänner|" +
        // The explicit yes/all wording distinguishes this from necessary-only consent.
        @"ja,\s*jag godkänner alla (cookies|kakor)|" +
        // Some banners omit "alla", for example Spotify's "Acceptera cookies".
        @"acceptera( alla)?( cookies| kakor)?|" +
        @"godkänn( alla( cookies| kakor)?)?|" +
        @"tillåt alla( cookies| kakor)?" +
        @")\s*[.!]?\s*$",
        RegexOptions.IgnoreCase);

    // Common Swedish and English Reject button names.
    private static readonly Regex RejectTextPattern = new(
        @"^\s*(" +
        @"reject( all( cookies)?)?|" +
        @"decline( all( cookies)?)?|" +
        @"deny all( cookies)?|" +
        @"nej tack|" +
        // Necessary-only consent rejects optional cookies even though it says "godkänner".
        @"nej,\s*jag godkänner bara nödvändiga (cookies|kakor)|" +
        @"avvisa( alla( cookies| kakor)?)?|" +
        @"neka( alla( cookies| kakor)?)?|" +
        @"avböj( alla( cookies| kakor)?)?" +
        @")\s*[.!]?\s*$",
        RegexOptions.IgnoreCase);

    // A settings-only banner is still a consent mechanism even without Accept or Reject.
    private static readonly Regex SettingsTextPattern = new(
        @"^\s*(cookie settings|cookieinställningar|consent settings|manage preferences|settings|fler val|inställningar|anpassa|hantera (cookies|samtycke))\s*[.!]?\s*$",
        RegexOptions.IgnoreCase);

    private readonly ILogger<ConsentScanner> _logger;
    private readonly Func<string, Task<bool>> _isAllowed;

    // Production uses the normal URL safety validator.
    public ConsentScanner(ILogger<ConsentScanner> logger)
        : this(logger, UrlSafetyValidator.IsAllowedAsync)
    {
    }

    // Tests can allow only their own local test server.
    internal ConsentScanner(
        ILogger<ConsentScanner> logger,
        Func<string, Task<bool>> isAllowed)
    {
        _logger = logger;
        _isAllowed = isAllowed;
    }

    // Public entry point: handle errors without confusing failure
    // with a completed search that found no banner.
    public async Task<ConsentScanResult> ScanAsync(
        Guid scanId,
        string url,
        CancellationToken cancellationToken = default)
    {
        return await RunSafelyAsync(
            scanId, url,
            () => ScanCoreAsync(scanId, url, cancellationToken),
            cancellationToken);
    }

    // Inspect the page the website scanner already opened.
    // The caller owns navigation, request safety checks and browser disposal.
    // This method leaves the page, cookies and context open for the next scan step.
    public Task<ConsentScanResult> ScanPageAsync(
        Guid scanId,
        IPage page,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);

        return RunSafelyAsync(
            scanId, page.Url,
            () => DetectOnPageAsync(scanId, page, cancellationToken),
            cancellationToken);
    }

    // Both entry points use the same failure handling.
    // A consent error becomes a Failed observation, while cancellation still stops the scan.
    private async Task<ConsentScanResult> RunSafelyAsync(
        Guid scanId,
        string sourcePageUrl,
        Func<Task<ConsentScanResult>> detect,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await detect();
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Let the caller handle cancellation.
            throw;
        }
        catch (Exception exception)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Keep technical error details in the server logs.
            _logger.LogWarning(
                exception,
                "Consent detection failed for scan {ScanId}.",
                scanId);

            return new ConsentScanResult
            {
                Observation = new ConsentObservation
                {
                    ScanId = scanId,
                    SourcePageUrl = sourcePageUrl,
                    DetectionStatus = ConsentDetectionStatus.Failed,
                    ErrorMessage = "Consent detection could not be completed."
                }
            };
        }
    }

    // Perform navigation and detection.
    // Only ScanAsync exposes this work to callers.
    private async Task<ConsentScanResult> ScanCoreAsync(
        Guid scanId,
        string url,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Validate the target before opening the browser.
        if (!await _isAllowed(url).WaitAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The target URL is not allowed.");
        }

        using var playwright = await Playwright.CreateAsync();

        cancellationToken.ThrowIfCancellationRequested();

        // Run Chromium without a visible window.
        // Resources are closed automatically when the method exits.
        await using var browser = await playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions
            {
                Headless = true,
                Timeout = 30_000
            });

        cancellationToken.ThrowIfCancellationRequested();

        // Create a clean session with separate cookies and storage.
        // Block service workers so requests can be intercepted by the guard.
        await using var context = await browser.NewContextAsync(
            new BrowserNewContextOptions
            {
                ServiceWorkers = ServiceWorkerPolicy.Block
            });

        context.SetDefaultTimeout(30_000);

        cancellationToken.ThrowIfCancellationRequested();

        // Use the same URL validator for navigation and subresources.
        var guard = new BrowserRequestGuard(_isAllowed, 30_000);

        await context.RouteAsync("**/*", guard.HandleAsync)
            .WaitAsync(cancellationToken);

        var page = await context.NewPageAsync()
            .WaitAsync(cancellationToken);

        // DOMContentLoaded does not mean all page scripts have finished.
        var response = await page.GotoAsync(
            url,
            new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = 30_000
            })
            .WaitAsync(cancellationToken);

        // A failed retrieval must not be reported as "no banner found".
        if (response is null || !response.Ok)
        {
            throw new HttpRequestException(
                "The scanned page could not be retrieved.");
        }

        var finalUrl = guard.FinalDocumentUrl ?? page.Url;

        if (!await _isAllowed(finalUrl).WaitAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The final URL is not allowed.");
        }

        // Standalone scans use exactly the same detection as scans on an existing page.
        return await DetectOnPageAsync(scanId, page, cancellationToken);
    }

    // Read the existing DOM without navigating, clicking or opening another context.
    private static async Task<ConsentScanResult> DetectOnPageAsync(
        Guid scanId,
        IPage page,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sourcePageUrl = page.Url;

        var detectedBanner = await FindBannerAsync(
            page,
            cancellationToken);

        if (detectedBanner is null)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return new ConsentScanResult
            {
                Observation = new ConsentObservation
                {
                    ScanId = scanId,
                    SourcePageUrl = sourcePageUrl,
                    DetectionStatus = ConsentDetectionStatus.NotDetected
                }
            };
        }

        // Search inside the banner to avoid unrelated page buttons.
        var acceptControl = await FindControlAsync(
            detectedBanner,
            AcceptTextPattern,
            cancellationToken);

        // Reject detection is independent of whether Accept was found.
        var rejectControl = await FindControlAsync(
            detectedBanner,
            RejectTextPattern,
            cancellationToken);

        var acceptSelector = await GetSelectorAsync(
            acceptControl,
            cancellationToken);

        var rejectSelector = await GetSelectorAsync(
            rejectControl,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        // Detection does not click controls or verify clickability.
        return new ConsentScanResult
        {
            Observation = new ConsentObservation
            {
                ScanId = scanId,
                SourcePageUrl = sourcePageUrl,
                DetectionStatus = ConsentDetectionStatus.Detected,
                AcceptControlDetected = acceptControl is not null,
                RejectControlDetected = rejectControl is not null
            },
            AcceptSelector = acceptSelector,
            RejectSelector = rejectSelector
        };
    }

    // Retry briefly because scripts may insert the banner after navigation.
    private static async Task<ILocator?> FindBannerAsync(
        IPage page,
        CancellationToken cancellationToken)
    {
        var candidates = page.Locator(BannerSelector);
        var timer = Stopwatch.StartNew();
        var detectionWindow = TimeSpan.FromSeconds(3);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // A banner can render before its buttons. Keep the best visible candidate
            // while waiting within the existing detection window for both controls.
            ILocator? bestBanner = null;
            var bestControlCount = -1;

            // Recount because the DOM may have changed.
            var count = await candidates.CountAsync()
                .WaitAsync(cancellationToken);

            for (var index = 0; index < count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var candidate = candidates.Nth(index);

                if (!await candidate.IsVisibleAsync()
                    .WaitAsync(cancellationToken))
                {
                    continue;
                }

                var text = await candidate.InnerTextAsync()
                    .WaitAsync(cancellationToken);

                // Text alone also matches cookie-policy articles and footer information.
                // Require a banner container or visible consent-related controls as well.
                if (ConsentTextPattern.IsMatch(text) &&
                    await HasBannerContextAsync(candidate, cancellationToken))
                {
                    var accept = await FindControlAsync(candidate, AcceptTextPattern, cancellationToken);
                    var reject = await FindControlAsync(candidate, RejectTextPattern, cancellationToken);
                    var controlCount = (accept is not null ? 1 : 0) + (reject is not null ? 1 : 0);
                    if (controlCount == 2)
                        return candidate;

                    // A nested text container must not hide a later candidate containing buttons.
                    if (controlCount > bestControlCount)
                    {
                        bestBanner = candidate;
                        bestControlCount = controlCount;
                    }
                }
            }

            var remaining = detectionWindow - timer.Elapsed;

            if (remaining <= TimeSpan.Zero)
            {
                // Missing controls are still a valid observation once the wait has finished.
                return bestBanner;
            }

            // Individual browser operations may extend the total duration.
            var delay = remaining < TimeSpan.FromMilliseconds(200)
                ? remaining
                : TimeSpan.FromMilliseconds(200);

            await Task.Delay(delay, cancellationToken);
        }
    }

    private static async Task<bool> HasBannerContextAsync(
        ILocator candidate,
        CancellationToken cancellationToken)
    {
        var context = await candidate.EvaluateAsync<string>(
            """
            element => {
                // A link or button can open a banner, but is not itself the banner.
                if (['a', 'button', 'input', 'select', 'textarea', 'html', 'body'].includes(element.localName))
                    return 'not-container';

                const role = (element.getAttribute('role') || '').toLowerCase();
                const name = `${element.id} ${element.className}`;
                const knownBanner = element.matches('#onetrust-banner-sdk, #CybotCookiebotDialog, .didomi-popup-container');
                const bannerName = /(cookie|consent)[-_ ]*(banner|dialog|modal|popup|notice)|(banner|dialog|modal|popup|notice)[-_ ]*(cookie|consent)/i.test(name);

                return knownBanner || bannerName || element.localName === 'dialog' || ['dialog', 'alertdialog'].includes(role)
                    || element.getAttribute('aria-modal') === 'true'
                    ? 'banner-container' : 'needs-controls';
            }
            """).WaitAsync(cancellationToken);

        // Explicit containers may be valid even if their buttons are missing or hidden.
        if (context == "banner-container") return true;
        if (context == "not-container") return false;

        // Generic cookie/consent names need stronger evidence than informational text.
        return await FindControlAsync(candidate, AcceptTextPattern, cancellationToken) is not null
            || await FindControlAsync(candidate, RejectTextPattern, cancellationToken) is not null
            || await FindControlAsync(candidate, SettingsTextPattern, cancellationToken) is not null;
    }

    // Find a visible button matching an accessible name.
    // Used for both Accept and Reject to avoid duplicated search logic.
    private static async Task<ILocator?> FindControlAsync(
        ILocator banner,
        Regex namePattern,
        CancellationToken cancellationToken)
    {
        var candidates = banner.GetByRole(
            AriaRole.Button,
            new LocatorGetByRoleOptions
            {
                NameRegex = namePattern
            });

        var count = await candidates.CountAsync()
            .WaitAsync(cancellationToken);

        for (var index = 0; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var candidate = candidates.Nth(index);

            if (await candidate.IsVisibleAsync()
                .WaitAsync(cancellationToken))
            {
                return candidate;
            }
        }

        return null;
    }

    // Build a CSS path based on the control's position in the current DOM.
    // Check the target before reuse because page structure can change.
    // This does not describe iframe or shadow-root boundaries.
    private static async Task<string?> GetSelectorAsync(
        ILocator? control,
        CancellationToken cancellationToken)
    {
        if (control is null)
        {
            return null;
        }

        return await control.EvaluateAsync<string>(
            """
            element => {
                const parts = [];

                while (element) {
                    const tag = element.localName;
                    const siblings = element.parentElement
                        ? Array.from(element.parentElement.children)
                            .filter(sibling => sibling.localName === tag)
                        : [element];

                    const position = siblings.indexOf(element) + 1;
                    parts.unshift(`${tag}:nth-of-type(${position})`);

                    element = element.parentElement;
                }

                return parts.join(' > ');
            }
            """).WaitAsync(cancellationToken);
    }

    // Reuse the same Reject names during detection and before interaction.
    internal static async Task<bool> IsRejectControlAsync(
        IPage page,
        ILocator control,
        CancellationToken cancellationToken)
    {
        var rejectButtons = page.GetByRole(
            AriaRole.Button,
            new PageGetByRoleOptions
            {
                NameRegex = RejectTextPattern
            });

        // The selected element must also match a recognized Reject button.
        var matches = await control.And(rejectButtons).CountAsync()
            .WaitAsync(cancellationToken);

        return matches == 1;
    }
}
