using GDPRScanner.Application.Abstractions.Observations;
using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Services;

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