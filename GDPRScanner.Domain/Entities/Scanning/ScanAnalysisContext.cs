using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Forms;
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


    ///========================= POLICY OBSERVATION =========================

    // Stores the outcome of searching for a privacy-policy link.
    //      May be further developed as list and collection
    public PrivacyPolicyObservation? PolicyObservation { get; set; }

    public CookieInformationObservation? CookieInformationObservation { get; init; }

    // Stores retrieved policy content when retrieval succeeds.
    public PrivacyPolicy? PolicyContent { get; set; }


    ///========================= COOKIE AND NETWORK REQUEST OBSERVATION =========================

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


    ///========================= FORM and FORM FIELD OBSERVATION =========================
    
    // Collects form and form field observations in the scanning context
    private readonly List<FormObservation> _formObservations = new();
    public IReadOnlyCollection<FormObservation> FormObservations => _formObservations.AsReadOnly();

    // Method to add multiple form observations to the context
    public void AddFormObservations(IEnumerable<FormObservation> formObservations)
    {
        ArgumentNullException.ThrowIfNull(formObservations);
        _formObservations.AddRange(formObservations);
    }

    ///========================= LIST FINDINGS =========================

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
}
