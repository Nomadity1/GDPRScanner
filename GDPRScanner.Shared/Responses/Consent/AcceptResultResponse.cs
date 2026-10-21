using GDPRScanner.Shared.DTOs.Consent;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses.Consent;

public sealed class AcceptResultResponse
{
    public Guid ScanId { get; init; }
    public string ScannedUrl { get; init; } = string.Empty;
    public ScanStatus Status { get; init; }

    // No saved observation yet. This is different from an observation with NotDetected.
    public ConsentObservationDto? Consent { get; init; }

    public AcceptScenarioDto? Accept { get; init; }

    // Overall scan error, separate from an error in Consent.DetectionStatus.
    public string? ErrorMessage { get; init; }
}
