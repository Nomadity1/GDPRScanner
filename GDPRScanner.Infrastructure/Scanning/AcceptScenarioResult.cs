
using GDPRScanner.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Infrastructure.Scanning
{
    // Class component that collects the results of a consent acceptance scenario 
    // The component reuses the snapshots of cookies and network requests to record the state of the webpage after consent acceptance
    public sealed class AcceptScenarioResult
    {
        public ConsentState ConsentState { get; init; }
            = ConsentState.Accepted;
        public bool AcceptClicked { get; init; }
        public string? AcceptButtonText { get; init; }
        public string? ErrorMessage { get; init; }
        public IReadOnlyCollection<AcceptedCookieSnapshot> Cookies { get; init; }
            = Array.Empty<AcceptedCookieSnapshot>();
        public IReadOnlyCollection<AcceptedNetworkSnapshot> NetworkRequests
        { get; init; }
            = Array.Empty<AcceptedNetworkSnapshot>();
    }

    // Snapshots to record the state of cookies and network requests AFTER consent acceptance
    public sealed record AcceptedCookieSnapshot(
        string Name,
        string Domain,
        string Path,
        string? Expires,
        bool Secure,
        bool HttpOnly,
        string SameSite);

    public sealed record AcceptedNetworkSnapshot(
        string Url,
        string Method,
        string ResourceType,
        int StatusCode,
        bool IsThirdParty);
}
