using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Domain.Entities;

// Class describing the state and content of the current scan 
public class ScanAnalysisContext
{
    public Guid ScanId { get; init; }

    public ScanTarget Target { get; init; } = null!;

    public ScanStatus Status { get; set; }

    // Stores the outcome of searching for a privacy-policy link.
    //      May be further developed as list and collection
    public PrivacyPolicyObservation? PolicyObservation { get; set; }

    // Stores retrieved policy content when retrieval succeeds.
    public PrivacyPolicy? PolicyContent { get; set; }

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

    // To be further developed 
    // What is the scan working with? What did it find?
    // Observations, Classifications, Evidence, Findings 
}