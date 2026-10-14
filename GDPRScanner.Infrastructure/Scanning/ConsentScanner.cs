using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Domain.Enums;
using GDPRScanner.Infrastructure.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace GDPRScanner.Infrastructure.Scanning;

public sealed class ConsentScanner : IConsentScanner
{
    // Possible banner containers.
    // Matches must also be visible and contain consent-related text.
    private const string BannerSelector =
        "#onetrust-banner-sdk, " +
        "#CybotCookiebotDialog, " +
        ".didomi-popup-container, " +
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
        @"accept( all( cookies)?)?|" +
        @"allow all( cookies)?|" +
        @"agree|i agree|" +
        @"acceptera( alla( cookies| kakor)?)?|" +
        @"godkänn( alla( cookies| kakor)?)?|" +
        @"tillåt alla( cookies| kakor)?" +
        @")\s*[.!]?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Common Swedish and English Reject button names.
    private static readonly Regex RejectTextPattern = new(
        @"^\s*(" +
        @"reject( all( cookies)?)?|" +
        @"decline( all( cookies)?)?|" +
        @"deny all( cookies)?|" +
        @"avvisa( alla( cookies| kakor)?)?|" +
        @"neka( alla( cookies| kakor)?)?|" +
        @"avböj( alla( cookies| kakor)?)?" +
        @")\s*[.!]?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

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
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await ScanCoreAsync(
                scanId,
                url,
                cancellationToken);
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
                    SourcePageUrl = url,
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
                    SourcePageUrl = finalUrl,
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
                SourcePageUrl = finalUrl,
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

                // This is a heuristic match, not proof of a consent mechanism.
                if (ConsentTextPattern.IsMatch(text))
                {
                    return candidate;
                }
            }

            var remaining = detectionWindow - timer.Elapsed;

            if (remaining <= TimeSpan.Zero)
            {
                return null;
            }

            // Individual browser operations may extend the total duration.
            var delay = remaining < TimeSpan.FromMilliseconds(200)
                ? remaining
                : TimeSpan.FromMilliseconds(200);

            await Task.Delay(delay, cancellationToken);
        }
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
}