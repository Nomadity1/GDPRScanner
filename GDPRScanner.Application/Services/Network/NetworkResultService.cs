using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Domain.Entities;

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