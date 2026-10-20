using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Application.Rules.PrivacyPolicy;

public sealed class PrivacyPolicyRetrievalFailedRule : IAnalysisRule
{
    public string RuleId => "PRIVACY_POLICY_RETRIEVAL_FAILED";

    public IEnumerable<Finding> Evaluate(
        ScanAnalysisContext context)
    {
        var observation = context.PolicyObservation;

        if (observation is null)
            yield break;

        if (observation.DetectionStatus !=
            PolicyDetectionStatus.Found ||
            string.IsNullOrWhiteSpace(observation.PolicyUrl) ||
            observation.RetrievalStatus !=
            PolicyRetrievalStatus.Failed)
            {
                yield break;
            }

            yield return new Finding(
                RuleId,
                FindingType.ManualReviewRequired,
                "Privacy policy content could not be retrieved",
                $"A potential privacy policy link was detected at " +
                $"'{observation.PolicyUrl}', but its content could not " +
                "be retrieved. The policy content and its legal " +
                "adequacy could not be assessed. Manual verification is required.",
                [observation.Id]);
    }
}
