using GDPRScanner.Application.Models.Scanning;

namespace GDPRScanner.Application.Abstractions.Scanning;

public interface IWebsiteScanner
{
    Task<WebsiteScanResult> ScanAsync(
        Guid scanId,
        string url,
        CancellationToken cancellationToken = default);
}