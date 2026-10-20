using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Application.Abstractions.Cookies;
using System.Collections.Concurrent;

namespace GDPRScanner.Infrastructure.Storage.Cookies;

public sealed class InMemoryCookieObservationStore
    : ICookieObservationStore
{
    private readonly ConcurrentDictionary<Guid, CookieObservation[]>
        _observations = new();

    public Task SaveAsync(
        Guid scanId,
        IReadOnlyCollection<CookieObservation> observations,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(observations);

        _observations[scanId] = observations.ToArray();

        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<CookieObservation>> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyCollection<CookieObservation> result =
            _observations.TryGetValue(scanId, out var observations)
                ? observations
                : Array.Empty<CookieObservation>();

        return Task.FromResult(result);
    }
}