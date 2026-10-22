using GDPRScanner.Application.Models.Consent;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Abstractions.Consent;

// Runs the Accept scenario on the page already opened by WebsiteScanner
public interface IAcceptPageScanner
{
    Task<AcceptScanResult> ScanAsync(
        IPage page,
        ConsentScanResult consentResult,
        CancellationToken cancellationToken = default);
}
