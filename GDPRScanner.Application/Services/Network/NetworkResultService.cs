using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Application.Abstractions.Network;

namespace GDPRScanner.Application.Services.Network;

public sealed class NetworkResultService(
    INetworkObservationStore store)
{
    public Task<IReadOnlyCollection<NetworkRequestObservation>> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default)
    {
        return store.GetAsync(scanId, cancellationToken);
    }
}