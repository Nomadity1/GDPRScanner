using GDPRScanner.Shared.DTOs.Cookies;

namespace GDPRScanner.Shared.Responses.Cookies;

public sealed class CookieObservationsResponse
{
    public Guid ScanId { get; init; }
    public int? BeforeChoiceCookieSnapshotCount { get; init; }

    public IReadOnlyCollection<CookieObservationDto> Observations
    { get; init; } = Array.Empty<CookieObservationDto>();
}