using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Application.Models.Consent;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Abstractions.Consent;

// Runs the Reject scenario on the page already opened by WebsiteScanner.
public interface IRejectPageScanner
{
    Task<RejectScanResult> ScanAsync(
        IPage page,
        ConsentScanResult consentResult,
        CancellationToken cancellationToken = default);
}