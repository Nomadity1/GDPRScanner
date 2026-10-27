using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses.Scanning;

public class ScanStatusResponse
{
    // Identifies the scan requested by the user.
    public Guid ScanId { get; set; }

    // Indicates whether the scan is queued, running, completed or failed.
    public ScanStatus Status { get; set; }

    public ScanPhase? Phase { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public long Revision { get; set; }

    // Server elapsed time avoids depending on the user's computer clock being synchronized with Azure.
    public double? ElapsedSeconds => StartedAtUtc is { } started
        ? Math.Max(0, ((CompletedAtUtc ?? DateTime.UtcNow) - started).TotalSeconds)
        : null;

    // Contains a user-friendly message when the scan fails.
    // Null means there is no error message.
    public string? ErrorMessage { get; set; }
} 