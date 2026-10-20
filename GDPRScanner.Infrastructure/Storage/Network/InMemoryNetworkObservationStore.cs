using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Application.Abstractions.Network;
using System.Collections.Concurrent;

namespace GDPRScanner.Infrastructure.Storage.Network;

public sealed class InMemoryNetworkObservationStore
    : INetworkObservationStore
{
    private readonly ConcurrentDictionary<Guid, NetworkRequestObservation[]>
        _observations = new();

    public Task SaveAsync(
        Guid scanId,
        IReadOnlyCollection<NetworkRequestObservation> observations,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(observations);

        _observations[scanId] = observations.ToArray();

        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<NetworkRequestObservation>> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyCollection<NetworkRequestObservation> result =
            _observations.TryGetValue(scanId, out var observations)
                ? observations
                : Array.Empty<NetworkRequestObservation>();

        return Task.FromResult(result);
    }
}