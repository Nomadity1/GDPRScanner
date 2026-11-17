using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Application.Abstractions.Forms;
using System.Collections.Concurrent;

namespace GDPRScanner.Infrastructure.Storage.Forms;

// In-memory implementation of the IFormObservationStore interface for storing form observations
public sealed class InMemoryFormObservationStore : IFormObservationStore
{
    private readonly ConcurrentDictionary<Guid, FormObservation[]> _observations = new();

    // Task to SAVE form observations
    public Task SaveFormObservationsAsync(
        Guid scanId,
        IReadOnlyCollection<FormObservation> observations,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(observations);
        _observations[scanId] = observations.ToArray();
        return Task.CompletedTask;
    }

    // Task to RETRIEVE form observations
    public Task<IReadOnlyCollection<FormObservation>> GetFormObservationsAsync(
        Guid scanId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyCollection<FormObservation> result =
            _observations.TryGetValue(scanId, out var observations)
                ? observations
                : Array.Empty<FormObservation>();
        return Task.FromResult(result);
    }
}
