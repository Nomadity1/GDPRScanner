namespace GDPRScanner.Domain.Enums.Consent;

public enum ConsentDetectionStatus
{
    NotDetected, // Indicates that consent was not detected
    Detected, // Indicates that consent was detected
    Failed // Indicates that the detection process failed
}