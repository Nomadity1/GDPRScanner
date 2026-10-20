using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Shared.DTOs.Network;
namespace GDPRScanner.Shared.DTOs.Consent;

/// <summary>
/// Describes cookie presence and request identities observed before and during Reject.
/// A removed request means it was not observed in the Reject window, not that it was blocked.
/// </summary>
public sealed class RejectComparisonDto
{
    public IReadOnlyCollection<CookieObservationDto> AddedCookies { get; init; } = Array.Empty<CookieObservationDto>();
    public IReadOnlyCollection<CookieObservationDto> RemovedCookies { get; init; } = Array.Empty<CookieObservationDto>();
    public IReadOnlyCollection<CookieObservationDto> RemainingCookies { get; init; } = Array.Empty<CookieObservationDto>();
    public IReadOnlyCollection<NetworkRequestObservationDto> AddedRequests { get; init; } = Array.Empty<NetworkRequestObservationDto>();
    public IReadOnlyCollection<NetworkRequestObservationDto> RemovedRequests { get; init; } = Array.Empty<NetworkRequestObservationDto>();
    public IReadOnlyCollection<NetworkRequestObservationDto> RemainingRequests { get; init; } = Array.Empty<NetworkRequestObservationDto>();
}
