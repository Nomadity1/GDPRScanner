using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Infrastructure.Security;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Consent;

public sealed class AcceptConsentRunner : IAcceptConsentRunner
{
    private readonly Func<string, Task<bool>> _isAllowed;
    private readonly float _timeoutMs;

    public AcceptConsentRunner()
        : this(UrlSafetyValidator.IsAllowedAsync, 30_000)
    {
    }

    internal AcceptConsentRunner(
        Func<string, Task<bool>> isAllowed,
        float timeoutMs = 30_000)
    {
        _isAllowed = isAllowed;
        _timeoutMs = timeoutMs;
    }

    public async Task<AcceptScenarioResult> RunAsync(
        Guid scanId, 
        string url,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!Uri.TryCreate(url, UriKind.Absolute, out var targetUri) ||
            (targetUri.Scheme != Uri.UriSchemeHttp &&
             targetUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException(
                "Only HTTP and HTTPS URLs are allowed.",
                nameof(url));
        }

        if (!await _isAllowed(url).WaitAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The target URL is not allowed.");
        }

        using var playwright = await Playwright.CreateAsync();

        await using var browser =
            await playwright.Chromium.LaunchAsync(
                new BrowserTypeLaunchOptions
                {
                    Headless = true
                });

        // A new context is essential: no cookies or local browser state
        // from the BeforeConsent or Reject scenarios may be reused.
        await using var context =
            await browser.NewContextAsync(
                new BrowserNewContextOptions
                {
                    ServiceWorkers = ServiceWorkerPolicy.Block
                });

        context.SetDefaultTimeout(_timeoutMs);

        var guard = new BrowserRequestGuard(
            _isAllowed,
            _timeoutMs);

        await context.RouteAsync("**/*", guard.HandleAsync);

        var page = await context.NewPageAsync();
        var requests = new List<AcceptedNetworkSnapshot>();

        // Subscribe before navigation so initial and subsequent requests
        // can be collected in this isolated context.
        page.RequestFinished += async (_, request) =>
        {
            try
            {
                var response = await request.ResponseAsync();

                if (response is null ||
                    !Uri.TryCreate(
                        request.Url,
                        UriKind.Absolute,
                        out var requestUri))
                {
                    return;
                }

                var isThirdParty = !string.Equals(
                    requestUri.Host,
                    targetUri.Host,
                    StringComparison.OrdinalIgnoreCase);

                requests.Add(new AcceptedNetworkSnapshot(
                    request.Url,
                    request.Method,
                    request.ResourceType,
                    response.Status,
                    isThirdParty));
            }
            catch
            {
                // A failed request is not a successful completed request.
                // Failed requests can be added separately if required.
            }
        };

        var response = await page.GotoAsync(
            url,
            new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = _timeoutMs
            });

        cancellationToken.ThrowIfCancellationRequested();

        if (response is null || !response.Ok)
        {
            throw new HttpRequestException(
                "The page could not be loaded for the Accept scenario.");
        }

        var finalUrl = guard.FinalDocumentUrl ?? page.Url;

        if (!await _isAllowed(finalUrl).WaitAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The final URL is not allowed.");
        }

        // Let consent-banner scripts finish initialising.
        await page.WaitForTimeoutAsync(500);

        var acceptButton = page.GetByRole(
            AriaRole.Button,
            new PageGetByRoleOptions
            {
                NameRegex = new System.Text.RegularExpressions.Regex(
                    @"^\s*(accept all|accept|allow all|agree|acceptera alla|acceptera|godkänn alla|godkänn)\s*$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            }).First;

        if (await acceptButton.CountAsync() == 0 ||
            !await acceptButton.IsVisibleAsync() ||
            !await acceptButton.IsEnabledAsync())
        {
            return new AcceptScenarioResult
            {
                AcceptClicked = false,
                ErrorMessage =
                    "No visible, enabled Accept button was found.",
                Cookies = await CaptureCookiesAsync(context, cancellationToken),
                NetworkRequests = requests.ToArray()
            };
        }

        var buttonText = await acceptButton.InnerTextAsync();

        await acceptButton.ClickAsync(
            new LocatorClickOptions
            {
                Timeout = _timeoutMs
            });

        cancellationToken.ThrowIfCancellationRequested();

        // Allow consent handlers, redirects and subsequent requests to run.
        await page.WaitForTimeoutAsync(1_500);

        cancellationToken.ThrowIfCancellationRequested();

        var cookies = await CaptureCookiesAsync(
            context,
            cancellationToken);

        return new AcceptScenarioResult
        {
            AcceptClicked = true,
            AcceptButtonText = buttonText.Trim(),
            Cookies = cookies,
            NetworkRequests = requests.ToArray()
        };
    }

    private static async Task<IReadOnlyCollection<AcceptedCookieSnapshot>>
        CaptureCookiesAsync(
            IBrowserContext context,
            CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cookies = await context.CookiesAsync();

        cancellationToken.ThrowIfCancellationRequested();

        return cookies.Select(cookie =>
            new AcceptedCookieSnapshot(
                cookie.Name,
                cookie.Domain,
                cookie.Path,
                cookie.Expires < 0
                    ? null
                    : DateTimeOffset
                        .FromUnixTimeSeconds((long)cookie.Expires)
                        .UtcDateTime
                        .ToString("O"),
                cookie.Secure,
                cookie.HttpOnly,
                cookie.SameSite.ToString()))
            .ToArray();
    }
}
