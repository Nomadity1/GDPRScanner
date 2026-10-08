using GDPRScanner.Application.Models;

namespace GDPRScanner.Application.Models;

// Represents the data returned by a website scan.
// The result currently contains privacy-policy link candidates.
// It can be extended later with observations about forms, cookies,
// third parties and other GDPR-related website features.

public sealed class WebsiteScanResult
{
    // The final page URL after navigation and redirects.
    public string SourcePageUrl { get; init; } = string.Empty;

    // Policy links found on the scanned page.
    public IReadOnlyCollection<PrivacyPolicyLinkCandidate>
        PolicyLinkCandidates
    { get; init; } =
        Array.Empty<PrivacyPolicyLinkCandidate>();
}