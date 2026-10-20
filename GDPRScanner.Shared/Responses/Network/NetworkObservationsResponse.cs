using GDPRScanner.Shared.DTOs.Network;

namespace GDPRScanner.Shared.Responses.Network;

public sealed class NetworkObservationsResponse
{
    public Guid ScanId { get; init; }

    public IReadOnlyCollection<NetworkRequestObservationDto> Observations
    { get; init; } = Array.Empty<NetworkRequestObservationDto>();
}