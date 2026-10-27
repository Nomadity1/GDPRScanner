using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Application.Models.Scanning
{
    // Represents the result of a website scan
    public class ScanResult
    {
        public Guid ScanId { get; set; } // Unique identifier for the scan
        public string Url { get; set; } = string.Empty; // URL of the scanned website
        public ScanStatus Status { get; set; } // Status of the scan
        public string ErrorMessage { get; set; } = string.Empty; // Error message if the scan failed

        public ScanPhase? Phase { get; set; }
        public DateTime? StartedAtUtc { get; set; }
        public DateTime? CompletedAtUtc { get; set; }
        public long Revision { get; set; }

        //public bool IsCompliant { get; set; } // Indicates if the website is GDPR compliant
        //public List<string> IssuesFound { get; set; } = new List<string>(); // List of issues found during the scan

    }
}
