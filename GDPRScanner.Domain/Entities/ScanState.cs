using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Domain.Models
{
    // Model representing the state of a scan
    public class ScanState
    {
        public Guid Id { get; init; }
        public string Url { get; init; } = string.Empty;
        public ScanStatus Status { get; set; }
        public DateTime StartedAtUtc { get; init; }
        public string? ErrorMessage { get; set; }
    }
}
