using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Enums.Consent;
using System.Collections.Concurrent;

namespace GDPRScanner.Infrastructure.Storage.Consent;

// Component to temporarily store and retrieve the raw results of an accept consent scenario in memory

// Shares Accept results between the worker and later result requests in the same process
// Saves read-only collection snapshots so later changes to input lists cannot change evidence
// Results are temporary and are lost when the process restarts
public sealed class InMemoryAcceptResultStore : IAcceptResultStore
{
    private readonly ConcurrentDictionary<Guid, AcceptAnalysisResult>
        _results = new();
    public Task SaveAsync(AcceptAnalysisResult result, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(result.Scenario);

        // Do not store a failed attempt as an empty successful comparison, or the reverse.
        if ((result.Scenario.Status == AcceptScenarioStatus.Completed) != (result.Comparison is not null))
            throw new ArgumentException("Only completed Accept scenarios must have a comparison.", nameof(result));

        var comparison = result.Comparison;
        _results[result.ScanId] = new AcceptAnalysisResult
        {
            ScanId = result.ScanId,
            Scenario = new AcceptScanResult
            {
                Status = result.Scenario.Status,
                AcceptanceMethod = result.Scenario.AcceptanceMethod,
                ErrorMessage = result.Scenario.ErrorMessage,
                Cookies = result.Scenario.Cookies.ToList().AsReadOnly(),
                NetworkRequests = result.Scenario.NetworkRequests.ToList().AsReadOnly()
            },
            Comparison = comparison is null ? null : new AcceptComparisonResult
            {
                AddedCookies = comparison.AddedCookies.ToList().AsReadOnly(),
                RemovedCookies = comparison.RemovedCookies.ToList().AsReadOnly(),
                RemainingCookies = comparison.RemainingCookies.ToList().AsReadOnly(),
                AddedRequests = comparison.AddedRequests.ToList().AsReadOnly(),
                RemovedRequests = comparison.RemovedRequests.ToList().AsReadOnly(),
                RemainingRequests = comparison.RemainingRequests.ToList().AsReadOnly()
            }
        };
        return Task.CompletedTask;
    }

    public Task<AcceptAnalysisResult?> GetAsync(Guid scanId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _results.TryGetValue(scanId, out var result);
        return Task.FromResult(result);
    }
}
