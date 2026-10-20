using GDPRScanner.Domain.Entities.Consent;

namespace GDPRScanner.Application.Abstractions.Consent;

// Stores one consent-detection observation per scan for later result retrieval.
public interface IConsentObservationStore
{
    // Saves the observation using its ScanId, replacing any previous result for that scan.
    Task SaveAsync(
        ConsentObservation observation,
        CancellationToken cancellationToken = default);

    // null means no observation has been saved for this scan.
    // NotDetected and Failed - ConsentObservation- are real observations and must remain distinguishable.
    Task<ConsentObservation?> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default);
}
