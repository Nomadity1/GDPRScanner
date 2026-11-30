using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Application.Models.Scanning;

// Represents the data returned by a website scan.
// The result currently contains privacy-policy link candidates.
// It can be extended later with observations about forms, cookies,
// third parties and other GDPR-related website features.

public sealed class WebsiteScanResult
{
    // ScanId
    public Guid ScanId { get; init; }

    // The final page URL after navigation and redirects.
    public string SourcePageUrl { get; init; } = string.Empty;

    ///============================= Privacy Policy Observations =============================///
    // Policy links found on the scanned page.
    public IReadOnlyCollection<PrivacyPolicyLinkCandidate>
        PolicyLinkCandidates
    { get; init; } =
        Array.Empty<PrivacyPolicyLinkCandidate>();

    // Observations about the privacy policy found on the scanned page.
    public PrivacyPolicyObservation? PrivacyPolicyObservation { get; init; }

    ///============================= Form Observations =============================///
    // Completed preserves compatibility for existing scanner implementations.
    public FormScanStatus FormStatus { get; init; } = FormScanStatus.Completed;
    public IReadOnlyList<BookingObservation> BookingObservations { get; init; } = [];

    public IReadOnlyList<FormObservation> FormObservations { get; init; }
    = Array.Empty<FormObservation>();

    ///============================= Cookie and network request Observations =============================///
    // Cookie information is a separate result from the privacy policy and the consent banner.
    public CookieInformationObservation? CookieInformationObservation { get; init; }

    // Collections for cookie & network request observations
    public IReadOnlyCollection<CookieObservation> CookieObservations
    { get; init; } = Array.Empty<CookieObservation>();
    public int? BeforeChoiceCookieSnapshotCount { get; init; }

    public IReadOnlyCollection<NetworkRequestObservation>
        NetworkRequestObservations
    { get; init; } =
                Array.Empty<NetworkRequestObservation>();

    ///============================= Consent Observations =============================///
    // The outcome of searching for a consent banner and its controls.
    public ConsentObservation? ConsentObservation { get; init; }

    // The outcome and observations from the Reject scenario.
    // null means the scenario has not been run.
    public RejectScanResult? RejectResult { get; init; }
    // Accept scenario observations - null means the scenario has not been run
    public AcceptScanResult? AcceptResult { get; init; }
}