using GDPRScanner.Shared.DTOs;

namespace GDPRScanner.Shared.Responses;

public sealed class CookieObservationsResponse
{
    public Guid ScanId { get; init; }

    public IReadOnlyCollection<CookieObservationDto> Observations
    { get; init; } = Array.Empty<CookieObservationDto>();
}