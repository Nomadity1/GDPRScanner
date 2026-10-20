using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses.Scanning
{
    // DTO-model that defines response from API to frontend
    public class StartScanResponse
    {
        public Guid ScanId { get; set; } 
        public ScanStatus Status { get; set; }

        // User-friendly message if the scan fails, null = no error message
        public string? ErrorMessage { get; set; }
    }
}
