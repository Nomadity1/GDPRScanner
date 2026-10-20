using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Abstractions.Consent;

namespace GDPRScanner.Application.Services.Consent;

/// <summary>
/// Retrieves saved Reject results without opening a browser or repeating the interaction.
/// </summary>
public sealed class RejectResultService(IRejectResultStore store)
{
    public Task<RejectAnalysisResult?> GetAsync(Guid scanId, CancellationToken cancellationToken = default) =>
        store.GetAsync(scanId, cancellationToken);
}
