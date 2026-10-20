using GDPRScanner.Application.Models.Consent;

namespace GDPRScanner.Application.Abstractions.Consent;

// Defines how the application requests consent detection.
public interface IConsentScanner
{
    Task<ConsentScanResult> ScanAsync(
        Guid scanId,
        string url,
        CancellationToken cancellationToken = default);
}