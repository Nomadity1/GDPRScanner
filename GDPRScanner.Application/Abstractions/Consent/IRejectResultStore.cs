using GDPRScanner.Application.Models.Consent;

namespace GDPRScanner.Application.Abstractions.Consent;

/// <summary>
/// Saves and retrieves the Reject scenario and comparison by scan ID.
/// No stored result is distinct from a saved failed or missing-control scenario.
/// </summary>
public interface IRejectResultStore
{
    Task SaveAsync(RejectAnalysisResult result, CancellationToken cancellationToken = default);
    Task<RejectAnalysisResult?> GetAsync(Guid scanId, CancellationToken cancellationToken = default);
}
