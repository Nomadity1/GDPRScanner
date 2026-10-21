using GDPRScanner.Application.Models.Consent;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Abstractions.Consent;

public interface IAcceptPageScanner
{
    Task<AcceptScanResult> ScanPageAsync(
        IPage page,
        ConsentScanResult consentResult,
        CancellationToken cancellationToken = default);
}