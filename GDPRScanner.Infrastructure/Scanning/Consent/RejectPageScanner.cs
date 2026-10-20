using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Application.Models.Consent;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Consent;

// Runs Reject on the existing page.
// The caller owns the page and is responsible for closing it.
public sealed class RejectPageScanner : IRejectPageScanner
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
        // Detection must provide both a control and a selector.
        if (!consentResult.Observation.RejectControlDetected ||
            string.IsNullOrWhiteSpace(consentResult.RejectSelector))
        {
            return new RejectScanResult
            {
                Status = RejectScenarioStatus.ControlMissing,
                ErrorMessage = "No Reject control was detected."
            };
        }

        // The DOM may have changed since consent detection.
        var rejectControl = page.Locator(
            consentResult.RejectSelector);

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

        var networkObservations =
            new List<NetworkRequestObservation>();

        // Collect requests during the click attempt and observation window.
        // These observations are returned only if the scenario completes.
        void OnRequest(object? sender, IRequest request)
        {
            if (!Uri.TryCreate(
                request.Url,
                UriKind.Absolute,
                out var uri))
            {
                return;
            }

            networkObservations.Add(
                new NetworkRequestObservation(
                    request.Url,
                    uri.Host,
                    request.ResourceType,
                    ConsentState.Rejected));
        }

        // Subscribe before clicking to capture immediately triggered requests.
        page.Request += OnRequest;

        try
        {
            try
            {
                // Playwright checks whether the button can receive the click.
                // Do not force a click through overlays or other obstacles.
                await rejectControl.ClickAsync(
                    new LocatorClickOptions
                    {
                        Timeout = 5_000
                    })
                    .WaitAsync(cancellationToken);
            }
            catch (PlaywrightException)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return new RejectScanResult
                {
                    Status = RejectScenarioStatus.InteractionFailed,
                    ErrorMessage =
                        "The Reject control could not be clicked."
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
                        ConsentState.Rejected))
                    .ToArray();

                cancellationToken.ThrowIfCancellationRequested();

                // Completed means the click and measurement finished.
                // It does not prove that the website respected the rejection.
                return new RejectScanResult
                {
                    Status = RejectScenarioStatus.Completed,
                    Cookies = cookieObservations,
                    NetworkRequests = networkObservations.ToArray()
                };
            }
            catch (Exception exception)
                when (exception is PlaywrightException or System.TimeoutException)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return new RejectScanResult
                {
                    Status = RejectScenarioStatus.ObservationFailed,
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