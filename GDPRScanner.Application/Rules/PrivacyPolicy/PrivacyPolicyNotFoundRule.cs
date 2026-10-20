using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Application.Rules.PrivacyPolicy;

// Rule to check if a privacy policy link was not found during the scan
// Link not found => Observation: no privacy policy link was 
public sealed class PrivacyPolicyNotFoundRule : IAnalysisRule
{
    public string RuleId => "PRIVACY_POLICY_NOT_FOUND";

    public IEnumerable<Finding> Evaluate(
        ScanAnalysisContext context)
    {
        var observation = context.PolicyObservation;

        if (observation is null)
            yield break;

        if (observation.DetectionStatus !=
            PolicyDetectionStatus.NotDetected || !observation.SearchCompleted)
        {
            yield break;
        }

        yield return new Finding(
            RuleId,
            FindingType.PotentialIssue,
            "Privacy policy link not detected",
            "No privacy policy link was detected within the " +
            "scan's search scope. A policy may exist elsewhere " +
            "on the website or may not have been discoverable " +
            "by this scan. Manual verification is recommended.",
            [observation.Id]);
    }
}
