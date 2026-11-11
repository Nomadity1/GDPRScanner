namespace GDPRScanner.Shared.DTOs.Cookies;

public sealed class CookieObservationDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Domain { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public bool Secure { get; init; }
    public bool HttpOnly { get; init; }
    public string? SameSite { get; init; }
    public DateTime? ExpiresAtUtc { get; init; }
    public string ConsentState { get; init; } = "Unknown";
    // Describe the domain relationship separately from consent state or tracking purpose.
    public string PartyType { get; init; } = "Unknown";

    // A derived assessment is available on the measured scenario’s cookie list.
    public CookiePurposeAssessmentDto? Assessment { get; init; }
}
