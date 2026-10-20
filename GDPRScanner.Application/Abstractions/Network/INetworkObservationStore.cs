using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Abstractions.Network;

public interface INetworkObservationStore
{
    Task SaveAsync(
        Guid scanId,
        IReadOnlyCollection<NetworkRequestObservation> observations,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<NetworkRequestObservation>> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default);
}