using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses
{
    // DTO-model that defines response from API to frontend
    public class StartScanResponse
    {
        public Guid ScanId { get; set; } 
        public ScanStatus Status { get; set; }
    }
}
