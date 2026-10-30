using GDPRScanner.Infrastructure.Security;
using GDPRScanner.Application.Abstractions.Cookies;

using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Application.Models.Consent;
using Microsoft.Playwright;
using System.Text.RegularExpressions;

namespace GDPRScanner.Infrastructure.Scanning.Consent;

public sealed class AcceptPageScanner(ICookiePartyClassifier cookiePartyClassifier) : IAcceptPageScanner
{
    private static readonly Regex AcceptTextPattern = new(
        @"^\s*(" +
        @"accept( all( cookies)?)?|" +
        @"allow all( cookies)?|" +
        @"agree|i agree|" +
        @"acceptera( alla( cookies| kakor)?)?|" +
        @"godkänn( alla( cookies| kakor)?)?|" +
        @"tillåt alla( cookies| kakor)?" +
        @")\s*[.!]?\s*$",
        RegexOptions.IgnoreCase);

    public async Task<AcceptScanResult> ScanAsync(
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
            throw;
        }
        catch (Exception exception)
            when (exception is PlaywrightException or TimeoutException)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return new AcceptScanResult
            {
                Status = AcceptScenarioStatus.InteractionFailed,
                ErrorMessage =
                    "The Accept control could not be checked or interacted with."
            };
        }
    }
    // ScanCoreAsync is a private method that performs the core scanning logic for the Accept scenario. It checks if the consent banner is detected, if the Accept control is present and visible, and if it can be clicked. It also observes network requests and cookies after clicking the Accept control.
    // The method returns an AcceptScanResult indicating the outcome of the scan.
    private async Task<AcceptScanResult> ScanCoreAsync(
        IPage page,
        ConsentScanResult consentResult,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (consentResult.Observation.DetectionStatus
                != ConsentDetectionStatus.Detected)
        {
            return new AcceptScanResult
            {
                Status = AcceptScenarioStatus.ControlMissing,
                ErrorMessage =
                    "No consent banner was detected for the Accept scenario."
            };
        }

        if (!consentResult.Observation.AcceptControlDetected ||
            string.IsNullOrWhiteSpace(consentResult.AcceptSelector))
        {
            return new AcceptScanResult
            {
                Status = AcceptScenarioStatus.ControlMissing,
                ErrorMessage =
                    "No direct Accept control was detected."
            };
        }

        var acceptControl = page.Locator(consentResult.AcceptSelector);

        var matchCount = await acceptControl.CountAsync()
            .WaitAsync(cancellationToken);

        if (matchCount != 1)
        {
            return new AcceptScanResult
            {
                Status = AcceptScenarioStatus.InteractionFailed,
                ErrorMessage =
                    "The detected Accept control could not be uniquely located."
            };
        }

        if (!await acceptControl.IsVisibleAsync()
            .WaitAsync(cancellationToken))
        {
            return new AcceptScanResult
            {
                Status = AcceptScenarioStatus.InteractionFailed,
                ErrorMessage =
                    "The detected Accept control is no longer visible."
            };
        }

        // Recheck the meaning of the selector before clicking.
        var recognizedAcceptButtons = page.GetByRole(
            AriaRole.Button,
            new PageGetByRoleOptions
            {
                NameRegex = AcceptTextPattern
            });

        var recognizedCount = await acceptControl
            .And(recognizedAcceptButtons)
            .CountAsync()
            .WaitAsync(cancellationToken);

        if (recognizedCount != 1)
        {
            return new AcceptScanResult
            {
                Status = AcceptScenarioStatus.InteractionFailed,
                ErrorMessage =
                    "The detected control no longer matches a recognized Accept button."
            };
        }

        if (!await acceptControl.IsEnabledAsync()
            .WaitAsync(cancellationToken))
        {
            return new AcceptScanResult
            {
                Status = AcceptScenarioStatus.InteractionFailed,
                ErrorMessage = "The detected Accept control is disabled."
            };
        }

        var networkObservations =
            new List<NetworkRequestObservation>();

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
                    ConsentState.Accepted));
        }

        // Start before clicking to capture requests triggered by the choice.
        page.Request += OnRequest;

        try
        {
            try
            {
                await acceptControl.ClickAsync(
                    new LocatorClickOptions
                    {
                        Timeout = 5_000
                    })
                    .WaitAsync(cancellationToken);
            }
            catch (Exception exception)
                when (exception is PlaywrightException or TimeoutException)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return new AcceptScanResult
                {
                    Status = AcceptScenarioStatus.InteractionFailed,
                    ErrorMessage = "The Accept control could not be clicked."
                };
            }

            try
            {
                // Bounded observation window, not a guarantee that all
                // asynchronous website activity has finished.
                await Task.Delay(
                    TimeSpan.FromSeconds(2),
                    cancellationToken);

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
                        ConsentState.Accepted,
                        cookiePartyClassifier.Classify(cookie.Domain, finalPageUrl)))
                    .ToArray();

                cancellationToken.ThrowIfCancellationRequested();

                return new AcceptScanResult
                {
                    Status = AcceptScenarioStatus.Completed,
                    AcceptanceMethod = AcceptanceMethod.DirectControl,
                    Cookies = cookieObservations,
                    NetworkRequests = networkObservations.ToArray()
                };
            }
            catch (Exception exception)
                when (exception is PlaywrightException or TimeoutException)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return new AcceptScanResult
                {
                    Status = AcceptScenarioStatus.ObservationFailed,
                    AcceptanceMethod = AcceptanceMethod.DirectControl,
                    ErrorMessage =
                        "The observations after Accept could not be collected."
                };
            }
        }
        finally
        {
            page.Request -= OnRequest;
        }
    }
}
