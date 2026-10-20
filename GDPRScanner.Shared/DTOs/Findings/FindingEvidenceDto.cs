namespace GDPRScanner.Shared.DTOs.Findings;

// Provides supporting evidence for a finding.
// Missing source URLs or text remain null rather than being invented.
//Sealed because this class is not intended to be inherited from.
public sealed class FindingEvidenceDto
{
    // Identifies the observation supporting the finding.
    public Guid ObservationId { get; init; }

    // Identifies the page where the evidence was observed.
    public string? SourceUrl { get; init; }

    // Contains supporting text when available, such as matched link text.
    public string? Text { get; init; }
}