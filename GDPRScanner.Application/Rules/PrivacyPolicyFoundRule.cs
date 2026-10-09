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
        ArgumentNullException.ThrowIfNull(context);

        var observation = context.PolicyObservation;

        if (observation is null ||
            observation.DetectionStatus != PolicyDetectionStatus.Found ||
            string.IsNullOrWhiteSpace(observation.PolicyUrl))
        {
            yield break;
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
