using GDPRScanner.Application.Abstractions.Analysis;
using System.Collections.Concurrent;
using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Infrastructure.Storage.Findings;

public sealed class InMemoryFindingStore : IFindingStore
{
    private readonly ConcurrentDictionary<Guid, Finding[]> _findings = new();

    public Task SaveAsync(
        Guid scanId,
        IReadOnlyCollection<Finding> findings,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(findings);

        _findings[scanId] = findings.ToArray();

        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<Finding>> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyCollection<Finding> result =
            _findings.TryGetValue(scanId, out var findings)
                ? findings
                : Array.Empty<Finding>();

        return Task.FromResult(result);
    }
}
