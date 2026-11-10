using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.ThirdParties;
using GDPRScanner.Domain.Enums.Consent;

using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Domain.Entities.Scanning;

// Class describing the state and content of the current scan 
public class ScanAnalysisContext
{
    public Guid ScanId { get; init; }

    public ScanTarget Target { get; init; } = null!;

    public ScanStatus Status { get; set; }

    // Stores the outcome of searching for a privacy-policy link.
    //      May be further developed as list and collection
    public PrivacyPolicyObservation? PolicyObservation { get; set; }

    public CookieInformationObservation? CookieInformationObservation { get; init; }

    // Stores retrieved policy content when retrieval succeeds.
    public PrivacyPolicy? PolicyContent { get; set; }

    // Properties to hold observations of cookies and network requests
    private readonly List<CookieObservation> _cookieObservations = [];
    private readonly List<NetworkRequestObservation>
        _networkRequestObservations = [];
    public IReadOnlyCollection<CookieObservation> CookieObservations =>
        _cookieObservations.AsReadOnly();
    public IReadOnlyCollection<NetworkRequestObservation>
        NetworkRequestObservations =>
            _networkRequestObservations.AsReadOnly();

    // Derived from confirmed third-party cookies and requests in completed measurements.
    // Keep the summary available to analysis without changing the original observations.
    private readonly List<ThirdPartyDomainObservation> _thirdPartyDomainObservations = [];
    public IReadOnlyCollection<ThirdPartyDomainObservation> ThirdPartyDomainObservations =>
        _thirdPartyDomainObservations.AsReadOnly();

    public void AddThirdPartyDomainObservations(IEnumerable<ThirdPartyDomainObservation> observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        _thirdPartyDomainObservations.AddRange(observations);
    }

    // Methods to add observations to the context
    public void AddCookieObservations(
        IEnumerable<CookieObservation> observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        _cookieObservations.AddRange(observations);
    }
    public void AddNetworkRequestObservations(
        IEnumerable<NetworkRequestObservation> observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        _networkRequestObservations.AddRange(observations);
    }

    // Make several findings possible by list 
    private readonly List<Finding> _findings = [];

    // Read-only collections to expose findings
    public IReadOnlyCollection<Finding> Findings =>
        _findings.AsReadOnly();

    // Method to add multiple findings to the context
    public void AddFindings(IEnumerable<Finding> findings)
    {
        ArgumentNullException.ThrowIfNull(findings);

        _findings.AddRange(findings);
    }


    ///========================= CONSENT OBSERVATION =========================

    // Stores the outcome of searching for a consent banner.
    public ConsentObservation? ConsentObservation { get; set; } // Nullable to indicate that consent observation may not have been performed yet.

    // Describes whether the Reject scenario was completed or why it could not run.
    public RejectScenarioStatus RejectStatus { get; set; }
        = RejectScenarioStatus.NotAttempted;

    // Accept scenario
    public ConsentState Accept { get; set; }
        = ConsentState.NotAttempted;
    public AcceptScenarioStatus AcceptStatus { get; set; }
    public string? AcceptErrorMessage { get; set; }

    // Explains a missing control, failed interaction or failed observation.
    public string? RejectErrorMessage { get; set; }

    // To be further developed 
    // What is the scan working with? What did it find?
    // Observations, Classifications, Evidence, Findings 
}
