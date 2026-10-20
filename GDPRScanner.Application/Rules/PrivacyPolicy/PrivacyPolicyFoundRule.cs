using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Domain.Enums;

namespace GDPRScanner.Application.Rules.PrivacyPolicy;

// Rule to checks if a privacy policy link was found during the scan.
// Link found => Observation: a potential privacy policy link was detected
public sealed class PrivacyPolicyFoundRule : IAnalysisRule
{
    public string RuleId => "PRIVACY_POLICY_FOUND";

    public IEnumerable<Finding> Evaluate(
        ScanAnalysisContext context)
    {
        var observation = context.PolicyObservation;

        if (observation is null)
            yield break;
        
        if (observation.DetectionStatus !=
            PolicyDetectionStatus.Found)
        {
            yield break;
        }
        
        yield return new Finding(
            RuleId,
            FindingType.Observed,
            "Privacy policy link detected",
            $"A potential privacy policy link was detected at " +
            $"'{observation.PolicyUrl}'. The policy content has " +
            "not necessarily been retrieved or assessed for " +
            "legal completeness or GDPR compliance.",
            [observation.Id]);
    }
}
