using GDPRScanner.Shared.DTOs.Consent;

namespace GDPRScanner.Shared.Responses.Consent;

// Response DTO to return FINDINGS from consent analysis rules
public sealed class ConsentFindingResponse
{
    public required string RuleId { get; init; }

    public required string Type { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public IReadOnlyCollection<Guid> SupportingObservationIds
    { get; init; } = Array.Empty<Guid>();

    public IReadOnlyCollection<ConsentFindingEvidenceDto> Evidence { get; init; } = [];
}
