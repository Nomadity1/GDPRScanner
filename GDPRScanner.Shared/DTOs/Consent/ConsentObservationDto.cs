namespace GDPRScanner.Shared.DTOs.Consent;

// Public consent-detection evidence. Browser locators stay inside Infrastructure.
public sealed class ConsentObservationDto
{
    public Guid Id { get; init; }
    public Guid ScanId { get; init; }
    public string SourcePageUrl { get; init; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; init; }

    // Detected, NotDetected or Failed describes detection, not the user's consent choice.
    public string DetectionStatus { get; init; } = string.Empty;
    public bool AcceptControlDetected { get; init; }
    public bool RejectControlDetected { get; init; }
    public bool SettingsControlDetected { get; init; }
    public bool PassiveConsentWordingDetected { get; init; }
    public string? PassiveConsentWordingText { get; init; }

    // A general detection error; technical exception details remain in server logs.
    public string? ErrorMessage { get; init; }
}
