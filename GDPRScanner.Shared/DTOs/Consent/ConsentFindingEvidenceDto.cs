namespace GDPRScanner.Shared.DTOs.Consent;

public sealed class ConsentFindingEvidenceDto
{
    public required Guid ObservationId { get; init; }
    public required string Kind { get; init; }
    public required string Domain { get; init; }
    public required string ConsentState { get; init; }
    public string? CookieName { get; init; }
    public string? CookiePath { get; init; }
    public bool? Secure { get; init; }
    public string? RequestUrl { get; init; }
    public string? ResourceType { get; init; }
    public string? MatchedText { get; init; }
    public string? SourcePageUrl { get; init; }
}
