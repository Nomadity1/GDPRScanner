using GDPRScanner.Application.Abstractions;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Domain.Enums;

namespace GDPRScanner.Application.Rules;

public sealed class PrivacyPolicyFoundRule : IAnalysisRule
{
    public string RuleId => "PRIVACY_POLICY_FOUND";

    public IEnumerable<Finding> Evaluate(
        ScanAnalysisContext context)
    { 
        IReadOnlyCollection<PrivacyPolicyObservation>? policyObservations = context.PolicyObservations;
        foreach (var observation in policyObservations)
        {
            if (observation.DetectionStatus !=
                    PolicyDetectionStatus.Found ||
                string.IsNullOrWhiteSpace(observation.PolicyUrl))
            {
                continue;
            }

            yield return new Finding(
                RuleId,
                FindingType.Observed,
                "Privacy policy link detected",
                $"A potential privacy policy link was detected at " +
                $"'{observation.PolicyUrl}'. The policy content has " +
                "not been assessed for legal completeness or GDPR compliance.",
                [observation.Id]);
        }
    }
}
