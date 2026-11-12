using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;

using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;

using GDPRScanner.Infrastructure.Scanning.Network;

using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Consent;
public sealed class BeforeConsentObserver(ICookiePartyClassifier cookiePartyClassifier, INetworkPartyClassifier networkPartyClassifier)
{
    private readonly NetworkRequestObserver _networkObserver = new(networkPartyClassifier, ConsentState.BeforeConsent);
    private bool _started;
    private void OnRequest(object? sender, IRequest request) => _networkObserver.Observe(request);
    public void Start(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (_started)
        {
            throw new InvalidOperationException(
                "The observer has already been started.");
        }
        _started = true;
        page.Request += OnRequest;
    }
    public async Task<IReadOnlyCollection<CookieObservation>>
        CaptureCookiesAsync(
            IBrowserContext browserContext,
            string? finalPageUrl,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(browserContext);
        cancellationToken.ThrowIfCancellationRequested();
        var cookies = await browserContext.CookiesAsync().WaitAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        // Compare every cookie with the main page after redirects, never with a request or iframe URL.
        // The classifier returns Unknown when either domain cannot be determined.
        return cookies.Select(cookie =>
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
                ConsentState.BeforeConsent,
                cookiePartyClassifier.Classify(cookie.Domain, finalPageUrl)))
            .ToArray();
    }
    public IReadOnlyCollection<NetworkRequestObservation>
        GetNetworkObservations(string? finalPageUrl = null)
    {
        return _networkObserver.GetObservations(finalPageUrl);
    }
    public void Stop(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (!_started)
        {
            return;
        }
        page.Request -= OnRequest;
        _started = false;
    }
}
