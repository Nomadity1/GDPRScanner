namespace GDPRScanner.Shared.DTOs.Findings;

// Exposes a finding and its supporting evidence to the frontend.
// Describes scan observations without claiming legal compliance.
public sealed class FindingDto
{
    public Guid Id { get; init; }

    // Identifies the rule that produced this finding.
    public string RuleId { get; init; } = string.Empty;

    // Observed, PotentialIssue or ManualReviewRequired.
    // The API maps the domain enum to its string representation.
    public string Type { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public IReadOnlyCollection<string>? FormFieldCategories { get; init; }

    // Supporting observations, including source and text when available.
    public IReadOnlyCollection<FindingEvidenceDto> Evidence { get; init; }
        = Array.Empty<FindingEvidenceDto>();
}