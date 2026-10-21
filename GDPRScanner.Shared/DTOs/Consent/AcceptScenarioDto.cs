using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Shared.DTOs.Network;
namespace GDPRScanner.Shared.DTOs.Consent;

// DTO for the result of the Accept scenario of a consent scan
public sealed class AcceptScenarioDto
{
    public string Status { get; init; } = string.Empty;
    public string AcceptanceMethod { get; init; } = "None";
    public string? ErrorMessage { get; init; }
    public IReadOnlyCollection<CookieObservationDto> Cookies { get; init; } = Array.Empty<CookieObservationDto>();
    public IReadOnlyCollection<NetworkRequestObservationDto> NetworkRequests { get; init; } = Array.Empty<NetworkRequestObservationDto>();
    public AcceptComparisonDto? Comparison { get; init; }
}
