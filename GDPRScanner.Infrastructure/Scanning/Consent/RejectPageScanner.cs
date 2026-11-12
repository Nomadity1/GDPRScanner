using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Models.Consent;

using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Enums.Consent;

using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Scanning.Network;
using GDPRScanner.Infrastructure.Security;

using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Consent;

/// <summary>
/// Prefers a detected direct Reject control and otherwise tries a recognized cookie settings flow.
/// Settings are confirmed only after all optional categories are verified as off; necessary cookies are untouched.
/// Measures cookies and requests using the existing page and preserves the rejection method even if measurement fails.
/// Unsupported settings and browser errors become scenario outcomes; cancellation still stops the scan.
/// </summary>
public sealed class RejectPageScanner(ICookiePartyClassifier cookiePartyClassifier, INetworkPartyClassifier networkPartyClassifier) : IRejectPageScanner
{
    // Handle browser errors from the checks performed before the click.
    // Click and observation errors have separate handling below.
    public async Task<RejectScanResult> ScanAsync(
        IPage page,
        ConsentScanResult consentResult,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(consentResult);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await ScanCoreAsync(
                page,
                consentResult,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Cancellation must stop the scan.
            throw;
        }
        catch (Exception exception)
            when (exception is PlaywrightException or System.TimeoutException)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return new RejectScanResult
            {
                Status = RejectScenarioStatus.InteractionFailed,
                ErrorMessage =
                    "The Reject control could not be checked or interacted with."
            };
        }
    }

    // Perform the scenario without opening or closing a browser session.
    private async Task<RejectScanResult> ScanCoreAsync(
        IPage page,
        ConsentScanResult consentResult,
        CancellationToken cancellationToken)
    {
        ILocator rejectControl;
        var method = RejectionMethod.DirectControl;
        ConsentPreferenceSettings? preferences = null;
        if (!consentResult.Observation.RejectControlDetected ||
            string.IsNullOrWhiteSpace(consentResult.RejectSelector))
        {
            if (consentResult.Observation.DetectionStatus != ConsentDetectionStatus.Detected)
                return new RejectScanResult { Status = RejectScenarioStatus.ControlMissing,
                    ErrorMessage = "No consent banner or direct Reject control was detected." };

            if (consentResult.PreferencesBannerSelector is { } selector &&
                await page.Locator(CookiebotRejectSettings.Root).CountAsync().WaitAsync(cancellationToken) == 0)
                preferences = new ConsentPreferenceSettings(page.Locator(selector));

            var preparation = preferences is null
                ? await CookiebotRejectSettings.PrepareAsync(page, cancellationToken)
                : await preferences.PrepareAsync(cancellationToken);
            if (preparation.Control is null)
                return new RejectScanResult
                {
                    Status = preparation.Supported ? RejectScenarioStatus.InteractionFailed : RejectScenarioStatus.SettingsUnsupported,
                    ErrorMessage = preparation.Error
                };
            rejectControl = preparation.Control;
            method = RejectionMethod.SettingsFlow;
        }
        else
        {
            // A stale selector must never turn a Reject attempt into an Accept click.
            rejectControl = page.Locator(consentResult.RejectSelector);

            var matchCount = await rejectControl.CountAsync()
                .WaitAsync(cancellationToken);

            // Do not guess which element to click.
            if (matchCount != 1)
            {
                return new RejectScanResult
                {
                    Status = RejectScenarioStatus.InteractionFailed,
                    ErrorMessage =
                        "The detected Reject control could not be uniquely located."
                };
            }

            // A previously detected control may now be hidden.
            if (!await rejectControl.IsVisibleAsync()
                .WaitAsync(cancellationToken))
            {
                return new RejectScanResult
                {
                    Status = RejectScenarioStatus.InteractionFailed,
                    ErrorMessage =
                        "The detected Reject control is no longer visible."
                };
            }

            // Check the button's meaning again before interacting.
            // A stale selector must not cause us to click Accept or another control.
            if (!await ConsentScanner.IsRejectControlAsync(
                page,
                rejectControl,
                cancellationToken))
            {
                return new RejectScanResult
                {
                    Status = RejectScenarioStatus.InteractionFailed,
                    ErrorMessage =
                        "The detected control no longer matches a recognized Reject button."
                };
            }

            // A visible button may still be disabled.
            if (!await rejectControl.IsEnabledAsync()
                .WaitAsync(cancellationToken))
            {
                return new RejectScanResult
                {
                    Status = RejectScenarioStatus.InteractionFailed,
                    ErrorMessage = "The detected Reject control is disabled."
                };
            }

        }

        var networkObserver = new NetworkRequestObserver(networkPartyClassifier, ConsentState.Rejected);
        // Observe requests from this page and its frames during the consent action and bounded window.
        void OnRequest(object? sender, IRequest request) => networkObserver.Observe(request);

        page.Request += OnRequest;

        try
        {
            try
            {
                // Re-read live category state immediately before committing a settings choice.
                if (method == RejectionMethod.SettingsFlow &&
                    !(preferences is null
                        ? await CookiebotRejectSettings.VerifyAsync(page, cancellationToken)
                        : await preferences.VerifyAsync(cancellationToken)))
                    return new RejectScanResult { Status = RejectScenarioStatus.InteractionFailed,
                        ErrorMessage = "Optional categories changed before confirmation. No selection was saved." };

                // Playwright checks whether the button can receive the click.
                // Do not force a click through overlays or other obstacles.
                await rejectControl.ClickAsync(
                    new LocatorClickOptions
                    {
                        Timeout = 5_000
                    })
                    .WaitAsync(cancellationToken);
                if (preferences is not null)
                    await preferences.WaitForDismissalAsync(cancellationToken);
            }
            catch (Exception exception)
                when (exception is PlaywrightException or System.TimeoutException)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return new RejectScanResult
                {
                    Status = RejectScenarioStatus.InteractionFailed,
                    ErrorMessage =
                        "The Reject control could not be clicked or its selection could not be confirmed."
                };
            }

            try
            {
                // Give the page a bounded period to react.
                // This window does not guarantee that all activity has finished.
                await Task.Delay(
                    TimeSpan.FromSeconds(2),
                    cancellationToken);

                // Capture cookies from the same browser context after Reject.
                var cookies = await page.Context.CookiesAsync()
                    .WaitAsync(cancellationToken);

                // Read the main-page URL after the action and its observation window.
                // Redirects may change the site; iframe and request URLs must not become the reference.
                var finalPageUrl = BrowserRequestGuard.GetFinalMainPageUrl(page);
                var cookieObservations = cookies.Select(cookie =>
                    new CookieObservation(
                        cookie.Name,
                        cookie.Domain,
                        cookie.Path,
                        cookie.Secure,
                        cookie.HttpOnly,
                        cookie.SameSite.ToString(),
                        cookie.Expires > 0
                            ? DateTimeOffset
                                .FromUnixTimeSeconds((long)cookie.Expires)
                                .UtcDateTime
                            : null,
                        ConsentState.Rejected,
                        cookiePartyClassifier.Classify(cookie.Domain, finalPageUrl)))
                    .ToArray();

                cancellationToken.ThrowIfCancellationRequested();

                // Completed means the click and measurement finished.
                // It does not prove that the website respected the rejection.
                return new RejectScanResult
                {
                    Status = RejectScenarioStatus.Completed,
                    RejectionMethod = method,
                    Cookies = cookieObservations,
                    NetworkRequests = networkObserver.GetObservations(finalPageUrl)
                };
            }
            catch (Exception exception)
                when (exception is PlaywrightException or System.TimeoutException)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return new RejectScanResult
                {
                    Status = RejectScenarioStatus.ObservationFailed,
                    RejectionMethod = method,
                    ErrorMessage =
                        "The observations after Reject could not be collected."
                };
            }
        }
        finally
        {
            // Remove the listener after success, failure or cancellation.
            page.Request -= OnRequest;
        }
    }
}