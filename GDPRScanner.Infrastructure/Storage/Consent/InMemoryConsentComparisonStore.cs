using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using System.Collections.Concurrent;

namespace GDPRScanner.Infrastructure.Storage.Consent;

/// <summary>
/// Stores comparison results temporarily in memory.
/// Results are lost when the application process restarts.
/// </summary>
public sealed class InMemoryConsentComparisonResultStore
    : IConsentComparisonResultStore
{
    private readonly ConcurrentDictionary<Guid, ConsentComparisonResult>
        _results = new();

    public Task SaveAsync(
        Guid scanId,
        ConsentComparisonResult result,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(result);

        // Store independent collection snapshots.
        var snapshot = new ConsentComparisonResult
        {
            BeforeConsentCookieCount = result.BeforeConsentCookieCount,
            RejectedCookieCount = result.RejectedCookieCount,
            AcceptedCookieCount = result.AcceptedCookieCount,

            AcceptClicked = result.AcceptClicked,
            AcceptErrorMessage = result.AcceptErrorMessage,

            CookiesAddedAfterAccept =
                result.CookiesAddedAfterAccept.ToArray(),

            CookiesRemovedAfterAccept =
                result.CookiesRemovedAfterAccept.ToArray(),

            CookiesUnchangedAfterAccept =
                result.CookiesUnchangedAfterAccept.ToArray(),

            RequestsAddedAfterAccept =
                result.RequestsAddedAfterAccept.ToArray(),

            RequestsRemovedAfterAccept =
                result.RequestsRemovedAfterAccept.ToArray()
        };

        _results[scanId] = snapshot;

        return Task.CompletedTask;
    }

    public Task<ConsentComparisonResult?> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _results.TryGetValue(scanId, out var result);

        return Task.FromResult(result);
    }
}