using GDPRScanner.Application.Models.Consent;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Abstractions.Consent;

// Browser-specific contract kept in Infrastructure so Application does not depend on Playwright.
public interface IConsentPageScanner
{
    // Inspect an already loaded page. The caller keeps ownership of its browser session.
    Task<ConsentScanResult> ScanPageAsync(
        Guid scanId,
        IPage page,
        CancellationToken cancellationToken = default);
}
