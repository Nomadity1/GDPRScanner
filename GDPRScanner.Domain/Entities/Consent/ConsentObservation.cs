using GDPRScanner.Domain.Enums.Consent;

namespace GDPRScanner.Domain.Entities.Consent;

// Class describes what was observed during a scan regarding consent detection on a website.
// It includes details such as the scan ID, the URL of the page where the observation was made,
// the timestamp of the observation, and the status of consent detection.

public sealed class ConsentObservation
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid ScanId { get; init; }

    public string SourcePageUrl { get; init; } = string.Empty;

    public DateTimeOffset ObservedAtUtc { get; init; }
        = DateTimeOffset.UtcNow;

    public ConsentDetectionStatus DetectionStatus { get; init; }

    public bool AcceptControlDetected { get; init; }

    public bool RejectControlDetected { get; init; }
    public bool SettingsControlDetected { get; init; }
    public string? PassiveConsentWordingText { get; init; }
    public bool PassiveConsentWordingDetected => !string.IsNullOrWhiteSpace(PassiveConsentWordingText);

    public string? ErrorMessage { get; init; }
}