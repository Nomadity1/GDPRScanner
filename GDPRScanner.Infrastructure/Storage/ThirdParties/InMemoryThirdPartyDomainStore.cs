using System.Collections.Concurrent;

using GDPRScanner.Application.Abstractions.ThirdParties;

using GDPRScanner.Domain.Entities.ThirdParties;

namespace GDPRScanner.Infrastructure.Storage.ThirdParties;

// Shares saved summaries between the worker and later result requests in this process.
// Like the existing observation stores, these results do not survive an app restart.
public sealed class InMemoryThirdPartyDomainStore : IThirdPartyDomainStore
{
    private readonly ConcurrentDictionary<Guid, IReadOnlyCollection<ThirdPartyDomainObservation>> _summaries = new();

    public Task SaveAsync(Guid scanId, IReadOnlyCollection<ThirdPartyDomainObservation> observations,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(observations);
        // Snapshot the collection and expose a read-only view, so neither the caller
        // nor a later reader can accidentally modify another request's result.
        _summaries[scanId] = Array.AsReadOnly(observations.ToArray());
        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<ThirdPartyDomainObservation>?> GetAsync(Guid scanId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _summaries.TryGetValue(scanId, out var observations);
        return Task.FromResult(observations);
    }
}
