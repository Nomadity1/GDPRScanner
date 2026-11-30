using System.Collections.Concurrent;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Domain.Entities.Forms;

namespace GDPRScanner.Infrastructure.Storage.Forms;

public sealed class InMemoryBookingObservationStore : IBookingObservationStore
{
    private readonly ConcurrentDictionary<Guid, BookingObservation[]> _observations = new();

    public Task SaveAsync(Guid scanId, IReadOnlyCollection<BookingObservation> observations, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _observations[scanId] = observations.ToArray();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<BookingObservation>> GetAsync(Guid scanId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<BookingObservation>>(_observations.TryGetValue(scanId, out var found) ? found : []);
    }
}
