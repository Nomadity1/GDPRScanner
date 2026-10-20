using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses.Scanning;

public class ScanStatusResponse
{
    // Identifies the scan requested by the user.
    public Guid ScanId { get; set; }

    // Indicates whether the scan is queued, running, completed or failed.
    public ScanStatus Status { get; set; }

    // Contains a user-friendly message when the scan fails.
    // Null means there is no error message.
    public string? ErrorMessage { get; set; }
} 