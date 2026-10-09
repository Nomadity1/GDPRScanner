using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Domain.Entities;

// Class describing the state and content of the current scan 
public class ScanAnalysisContext
{
    public Guid ScanId { get; init; }

    public ScanTarget Target { get; init; } = null!;

    public ScanStatus Status { get; set; }

    // Stores retrieved policy content when retrieval succeeds.
    public PrivacyPolicy? PolicyContent { get; set; }

    // Stores the outcome of searching for a privacy-policy link.
    // Make several observations and findings possible by lists 
    private readonly List<PrivacyPolicyObservation> _policyObservations = [];
    private readonly List<Finding> _findings = [];

    // Read-only collections to expose policy observations and findings
    public IReadOnlyCollection<PrivacyPolicyObservation>? PolicyObservations => _policyObservations.AsReadOnly(); 
    public IReadOnlyCollection<Finding> Findings => _findings.AsReadOnly();
     
    // Methods to add multiple observations and findings to the context
    public void AddPrivacyPolicyObservation(
        IEnumerable<PrivacyPolicyObservation> policyObservations)
    { 
        ArgumentNullException.ThrowIfNull(policyObservations);

        _policyObservations.AddRange(policyObservations);
    }
    public void AddFindings(IEnumerable<Finding> findings)
    {
        ArgumentNullException.ThrowIfNull(findings);

        _findings.AddRange(findings);
    }

    // To be further developed 
    // What is the scan working with? What did it find?
    // Observations, Classifications, Evidence, Findings 
}