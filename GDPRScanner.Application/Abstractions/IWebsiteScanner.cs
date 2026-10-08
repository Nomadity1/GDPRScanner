using GDPRScanner.Application.Models;

namespace GDPRScanner.Application.Abstractions;

public interface IWebsiteScanner
{
    Task<WebsiteScanResult> ScanAsync(
        string url,
        CancellationToken cancellationToken = default);
}