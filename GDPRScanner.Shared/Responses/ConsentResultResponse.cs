using GDPRScanner.Shared.DTOs;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses;

public sealed class ConsentResultResponse
{
    public Guid ScanId { get; init; }
    public string ScannedUrl { get; init; } = string.Empty;
    public ScanStatus Status { get; init; }

    // No saved observation yet. This is different from an observation with NotDetected.
    public ConsentObservationDto? Consent { get; init; }

    // Overall scan error, separate from an error in Consent.DetectionStatus.
    public string? ErrorMessage { get; init; }
}
