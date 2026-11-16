namespace GDPRScanner.Shared.DTOs.Network;

public sealed record NetworkRequestPurposeAssessmentDto(
    string Kind, string Label, string Reason, string? Path, bool ReviewFirst)
{
    public string? ReasonCode { get; init; }
}
