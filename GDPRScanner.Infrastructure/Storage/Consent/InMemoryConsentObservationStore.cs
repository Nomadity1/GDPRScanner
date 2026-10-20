using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Application.Abstractions.Consent;
using System.Collections.Concurrent;

namespace GDPRScanner.Infrastructure.Storage.Consent;

// Shared by worker and result requests. Data lasts only while the process is running.
public sealed class InMemoryConsentObservationStore : IConsentObservationStore
{
    private readonly ConcurrentDictionary<Guid, ConsentObservation> _observations = new();

    public Task SaveAsync(
        ConsentObservation observation,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(observation);

        // Use the observation's own ScanId so it cannot be saved under a different scan.
        // ConsentObservation is sealed and has init-only values, so it can be shared safely.
        _observations[observation.ScanId] = observation;
        return Task.CompletedTask;
    }

    public Task<ConsentObservation?> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _observations.TryGetValue(scanId, out var observation);
        return Task.FromResult(observation);
    }
}
