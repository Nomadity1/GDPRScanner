using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Domain.Entities.PrivacyPolicies;

// Stores the policy observation, optional content and generated findings.
public class PrivacyPolicyResult
{
    public required PrivacyPolicyObservation Observation { get; init; }

    public PrivacyPolicy? Content { get; init; }

    // Findings generated for this scan.
    // An empty collection does not confirm that the website has no issues.
    public IReadOnlyCollection<Finding> Findings { get; init; }
        = Array.Empty<Finding>();
}