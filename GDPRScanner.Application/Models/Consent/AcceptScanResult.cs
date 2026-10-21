using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;

namespace GDPRScanner.Application.Models.Consent
{
    // Contains the outcome of the Accept attempt and its observations
    // IS ScanId needed here? ****************************************
    public sealed class AcceptScanResult
    {
        public required AcceptScenarioStatus Status { get; init; }

        // Identifies the method used or attempted to accept consent 
        public AcceptanceMethod AcceptanceMethod { get; init; }
            = AcceptanceMethod.None;

        // Cookies present in the browser context after Accept
        public IReadOnlyCollection<CookieObservation> Cookies { get; init; }
            = Array.Empty<CookieObservation>();

        // Requests observed during the Accept interaction and the following observation window
        public IReadOnlyCollection<NetworkRequestObservation> NetworkRequests { get; init; }
            = Array.Empty<NetworkRequestObservation>();

        // Explains why the scenario could not be completed
        public string? ErrorMessage { get; init; }
    }
}
