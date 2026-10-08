using GDPRScanner.Application.Models;

namespace GDPRScanner.Application.Abstractions;

public interface IWebsiteScanner
{
    Task<WebsiteScanResult> ScanAsync(
        Guid scanId,
        string url,
        CancellationToken cancellationToken = default);
}