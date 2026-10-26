using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Shared.DTOs.Network;
namespace GDPRScanner.Shared.DTOs.Consent;

// DTO for the result of comparing the state of cookies and network requests before and after accepting consent
public sealed class AcceptComparisonDto
{
    public IReadOnlyCollection<CookieObservationDto> AddedCookies { get; init; } = Array.Empty<CookieObservationDto>();
    public IReadOnlyCollection<CookieObservationDto> RemovedCookies { get; init; } = Array.Empty<CookieObservationDto>();
    public IReadOnlyCollection<CookieObservationDto> RemainingCookies { get; init; } = Array.Empty<CookieObservationDto>();
    public IReadOnlyCollection<NetworkRequestObservationDto> AddedRequests { get; init; } = Array.Empty<NetworkRequestObservationDto>();
    public IReadOnlyCollection<NetworkRequestObservationDto> RemovedRequests { get; init; } = Array.Empty<NetworkRequestObservationDto>();
    public IReadOnlyCollection<NetworkRequestObservationDto> RemainingRequests { get; init; } = Array.Empty<NetworkRequestObservationDto>();
}
