using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Shared.DTOs.Network;
namespace GDPRScanner.Shared.DTOs.Consent;

/// <summary>
/// Returns the Reject attempt's outcome, observations and optional comparison.
/// Only a completed scenario has a comparison; failure is not an empty successful measurement.
/// </summary>
public sealed class RejectScenarioDto
{
    public string Status { get; init; } = string.Empty;
    public string RejectionMethod { get; init; } = "None";
    public string? ErrorMessage { get; init; }
    public IReadOnlyCollection<CookieObservationDto> Cookies { get; init; } = Array.Empty<CookieObservationDto>();
    public IReadOnlyCollection<NetworkRequestObservationDto> NetworkRequests { get; init; } = Array.Empty<NetworkRequestObservationDto>();
    public RejectComparisonDto? Comparison { get; init; }
}
