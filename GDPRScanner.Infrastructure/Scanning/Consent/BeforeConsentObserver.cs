using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Consent;
public sealed class BeforeConsentObserver
{
    private readonly List<NetworkRequestObservation>
        _networkObservations = [];
    private bool _started;
    private void OnRequest(object? sender, IRequest request)
    {
        if (!Uri.TryCreate(
                request.Url,
                UriKind.Absolute,
                out var uri))
        {
            return;
        }
        _networkObservations.Add(
            new NetworkRequestObservation(
                request.Url,
                uri.Host,
                request.ResourceType,
                ConsentState.BeforeConsent));
    }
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
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(browserContext);
        cancellationToken.ThrowIfCancellationRequested();
        var cookies = await browserContext.CookiesAsync();
        cancellationToken.ThrowIfCancellationRequested();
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
                ConsentState.BeforeConsent))
            .ToArray();
    }
    public IReadOnlyCollection<NetworkRequestObservation>
        GetNetworkObservations()
    {
        return _networkObservations.ToArray();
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
