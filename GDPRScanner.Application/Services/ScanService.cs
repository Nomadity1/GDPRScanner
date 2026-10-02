using GDPRScanner.Domain.Models;
using GDPRScanner.Shared.Enums;
using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;

namespace GDPRScanner.Application.Services
{
    // Service responsible for handling scan operations
    public class ScanService
    {
        private readonly IWebsiteScanner _websiteScanner;
        private readonly IScanStateStore _scanStateStore;
        public ScanService(IWebsiteScanner websiteScanner, IScanStateStore scanStateStore)
        {
            _websiteScanner = websiteScanner;
            _scanStateStore = scanStateStore;
        }

        public async Task<ScanResult> ScanAsync(string url)
        {
            // Validate the URL
            // Check if the URL is null or empty
            if (string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("URL is required.", nameof(url));

            // Check if the URL is a valid HTTP or HTTPS URL
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                throw new ArgumentException("Invalid URL.", nameof(url));

            // Check if the URL is a valid absolute URI
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                throw new ArgumentException("Only HTTP or HTTPS URLs are allowed.", nameof(url));


            // Create ScanId 
            var scanId = Guid.NewGuid();
            
            // Create initial state
            var state = new ScanState
            {
                Id = scanId,
                Url = url.ToString(),
                Status = ScanStatus.Queued,
                StartedAtUtc = DateTime.UtcNow
            };

            // Store state in memory
            _scanStateStore.Add(state); 

            // Start scan
            state.Status = ScanStatus.Running; 

            try
            {                 // Perform the scan using the injected scanner
                await _websiteScanner.ScanAsync(url);
                state.Status = ScanStatus.Completed;
            }
            catch (Exception ex)
            {
                state.Status = ScanStatus.Failed;
                state.ErrorMessage = ex.Message;
            }
            // Return results
            return new ScanResult
            {
                ScanId = scanId,
                Status = state.Status,
                ErrorMessage = state.ErrorMessage
            };
        }
    }
}
