using GDPRScanner.Shared.DTOs;

namespace GDPRScanner.Shared.Responses;

public sealed class NetworkObservationsResponse
{
    public Guid ScanId { get; init; }

    public IReadOnlyCollection<NetworkRequestObservationDto> Observations
    { get; init; } = Array.Empty<NetworkRequestObservationDto>();
}