namespace GDPRScanner.Shared.DTOs.Network;

public sealed class NetworkRequestObservationDto
{
    public Guid Id { get; init; }
    public string RequestUrl { get; init; } = string.Empty;
    public string Domain { get; init; } = string.Empty;
    public string ResourceType { get; init; } = string.Empty;
    public string ConsentState { get; init; } = "Unknown";

    // Domain relationship, independent of consent state or tracking purpose.
    public string PartyType { get; init; } = "Unknown";

    // One row can represent repeated requests. Sum this field to obtain the captured request count.
    public int OccurrenceCount { get; init; } = 1;

    public NetworkRequestPurposeAssessmentDto? Assessment { get; init; }
}
