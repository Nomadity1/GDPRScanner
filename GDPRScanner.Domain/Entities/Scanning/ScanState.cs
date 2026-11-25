using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Domain.Entities.Scanning
{
    // Entity (model) representing the state of a scan
    public class ScanState
    {
        // Property that creates a unique identifier for the scan
        public Guid Id { get; init; }

        // String property that carries the URL of the target being scanned
        public string Url { get; init; } = string.Empty;
        
        // Property setting and carrying the status of the scan (e.g., Pending, InProgress, Completed, Failed)
        public ScanStatus Status { get; set; }

        // Current work and ordering number for snapshots arriving through HTTP or SignalR.
        public ScanPhase? Phase { get; set; }
        public long Revision { get; set; }

        // Property setting and carrying the timestamp when the scan was created
        public DateTime CreatedAtUtc { get; init; }

        // Property setting and carrying the timestamp when the scan was started
        public DateTime? StartedAtUtc { get; set; } // Nullable DateTime to indicate that the scan may not have started yet

        // Property setting and carrying the timestamp when the scan was completed
        public DateTime? CompletedAtUtc { get; set; } // Nullable DateTime to indicate that the scan may not have completed yet

        // Property setting and carrying the error message if the scan failed, otherwise it can be null
        public string? ErrorMessage { get; set; }

        public CookieInformationObservation? CookieInformationObservation { get; set; }
        public int? BeforeChoiceCookieSnapshotCount { get; set; }
        public FormScanStatus? FormStatus { get; set; }
    }
}
