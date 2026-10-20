using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;

namespace GDPRScanner.Application.Models.Consent;

// Compares a completed Reject measurement with BeforeConsent.
public sealed class RejectComparisonResult
{
    public IReadOnlyCollection<CookieObservation> AddedCookies { get; init; }
        = Array.Empty<CookieObservation>();

    public IReadOnlyCollection<CookieObservation> RemovedCookies { get; init; }
        = Array.Empty<CookieObservation>();

    public IReadOnlyCollection<CookieObservation> RemainingCookies { get; init; }
        = Array.Empty<CookieObservation>();

    public IReadOnlyCollection<NetworkRequestObservation> AddedRequests { get; init; }
        = Array.Empty<NetworkRequestObservation>();

    public IReadOnlyCollection<NetworkRequestObservation> RemovedRequests { get; init; }
        = Array.Empty<NetworkRequestObservation>();

    public IReadOnlyCollection<NetworkRequestObservation> RemainingRequests { get; init; }
        = Array.Empty<NetworkRequestObservation>();
}