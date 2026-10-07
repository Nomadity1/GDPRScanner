namespace GDPRScanner.Domain.Enums;

// Describes the outcome of searching for a privacy-policy link.
public enum PolicyDetectionStatus
{
    Found,
    NotDetected,
    CouldNotCheck
}