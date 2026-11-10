namespace GDPRScanner.Shared.DTOs.ThirdParties;

public sealed class ThirdPartyServiceDto
{
    public Guid Id { get; init; }
    public string Domain { get; init; } = string.Empty;
    public string ConsentState { get; init; } = "Unknown";
    public int ObservationCount { get; init; }
    public int RequestCount { get; init; }

    // Unknown services stay null; do not substitute a guessed name or category.
    public string? ServiceName { get; init; }
    public string? ServiceCategory { get; init; }
}
