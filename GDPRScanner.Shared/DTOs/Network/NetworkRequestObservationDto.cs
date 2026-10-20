namespace GDPRScanner.Shared.DTOs.Network;

public sealed class NetworkRequestObservationDto
{
    public Guid Id { get; init; }
    public string RequestUrl { get; init; } = string.Empty;
    public string Domain { get; init; } = string.Empty;
    public string ResourceType { get; init; } = string.Empty;
    public string ConsentState { get; init; } = "Unknown";
}
