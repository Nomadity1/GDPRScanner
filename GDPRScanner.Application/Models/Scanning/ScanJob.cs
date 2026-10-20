namespace GDPRScanner.Application.Models.Scanning
{
    // Record creates an immutable data structure
    // for a scan job with a unique identifier and a URL to be scanned
    public record ScanJob(Guid ScanId, string Url); 
}
