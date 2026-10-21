using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;

namespace GDPRScanner.Application.Models.Consent;

// Contains the outcome of the Reject attempt and its observations.
public sealed class RejectScanResult
{
    public required RejectScenarioStatus Status { get; init; }

    // Identifies the rejection action that was successfully performed.
    public RejectionMethod RejectionMethod { get; init; }
        = RejectionMethod.None;

    // Cookies present in the browser context after Reject.
    public IReadOnlyCollection<CookieObservation> Cookies { get; init; }
        = Array.Empty<CookieObservation>();

    // Requests observed during the Reject interaction and the following observation window.
    public IReadOnlyCollection<NetworkRequestObservation> NetworkRequests { get; init; }
        = Array.Empty<NetworkRequestObservation>();

    // Explains why the scenario could not be completed.
    public string? ErrorMessage { get; init; }
}