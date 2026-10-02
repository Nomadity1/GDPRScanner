using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses
{
    public class ScanResponse
    {
        public Guid ScanId { get; set; } 
        public ScanStatus Status { get; set; }
    }
}
