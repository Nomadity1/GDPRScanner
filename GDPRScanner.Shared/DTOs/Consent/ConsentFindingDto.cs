namespace GDPRScanner.Shared.DTOs;

public sealed record ConsentFindingDto(
    string RuleId,
    string Type,
    string Title,
    string Description,
    IReadOnlyCollection<Guid> SupportingObservationIds);