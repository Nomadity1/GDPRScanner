using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Application.Abstractions.Consent;

namespace GDPRScanner.Application.Services.Consent;

// Retrieve stored detection results without opening a browser or running a new scan.
public sealed class ConsentResultService(IConsentObservationStore store)
{
    public Task<ConsentObservation?> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default)
    {
        return store.GetAsync(scanId, cancellationToken);
    }
}
