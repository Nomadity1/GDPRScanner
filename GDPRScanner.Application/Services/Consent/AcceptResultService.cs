using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Abstractions.Consent;

namespace GDPRScanner.Application.Services.Consent;

// Retrieves saved Accept results without opening a browser or repeating the interaction
public sealed class AcceptResultService(IAcceptResultStore store)
{
    public Task<AcceptAnalysisResult?> GetAsync(Guid scanId, 
        CancellationToken cancellationToken = default) =>
        store.GetAsync(scanId, cancellationToken);
}
