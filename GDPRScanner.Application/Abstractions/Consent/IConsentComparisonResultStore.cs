using GDPRScanner.Application.Models.Consent;

namespace GDPRScanner.Application.Abstractions.Consent;

// Stores and retrieves the completed comparison for a scan
// This is separate from the raw Accept scenario result
public interface IConsentComparisonResultStore
{
    Task SaveAsync(
        Guid scanId,
        ConsentComparisonResult result,
        CancellationToken cancellationToken = default);

    Task<ConsentComparisonResult?> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default);
}