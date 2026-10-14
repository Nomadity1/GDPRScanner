using GDPRScanner.Application.Models;

namespace GDPRScanner.Application.Abstractions;

// Defines how the application requests consent detection.
public interface IConsentScanner
{
    Task<ConsentScanResult> ScanAsync(
        Guid scanId,
        string url,
        CancellationToken cancellationToken = default);
}