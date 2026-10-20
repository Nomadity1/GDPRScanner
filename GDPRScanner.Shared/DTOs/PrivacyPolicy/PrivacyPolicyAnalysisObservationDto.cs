namespace GDPRScanner.Shared.DTOs.PrivacyPolicy;

// Public representation of one privacy-policy content analysis result.
public sealed class PrivacyPolicyAnalysisObservationDto
{
    public string Category { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? EvidenceText { get; init; }
}
