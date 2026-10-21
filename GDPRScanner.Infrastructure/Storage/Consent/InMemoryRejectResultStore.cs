using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Abstractions.Consent;
using System.Collections.Concurrent;

namespace GDPRScanner.Infrastructure.Storage.Consent;

/// <summary>
/// Shares Reject results between the worker and later result requests in the same process.
/// Saves read-only collection snapshots so later changes to input lists cannot change evidence.
/// Results are temporary and are lost when the process restarts.
/// </summary>
public sealed class InMemoryRejectResultStore : IRejectResultStore
{
    private readonly ConcurrentDictionary<Guid, RejectAnalysisResult> _results = new();

    public Task SaveAsync(RejectAnalysisResult result, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(result.Scenario);

        // Do not store a failed attempt as an empty successful comparison, or the reverse.
        if ((result.Scenario.Status == RejectScenarioStatus.Completed) != (result.Comparison is not null))
            throw new ArgumentException("Only completed Reject scenarios must have a comparison.", nameof(result));

        var comparison = result.Comparison;
        _results[result.ScanId] = new RejectAnalysisResult
        {
            ScanId = result.ScanId,
            Scenario = new RejectScanResult
            {
                Status = result.Scenario.Status,
                RejectionMethod = result.Scenario.RejectionMethod,
                ErrorMessage = result.Scenario.ErrorMessage,
                Cookies = result.Scenario.Cookies.ToList().AsReadOnly(),
                NetworkRequests = result.Scenario.NetworkRequests.ToList().AsReadOnly()
            },
            Comparison = comparison is null ? null : new RejectComparisonResult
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

    public Task<RejectAnalysisResult?> GetAsync(Guid scanId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _results.TryGetValue(scanId, out var result);
        return Task.FromResult(result);
    }
}
