using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Application.Rules.PrivacyPolicy;

public sealed class PrivacyPolicyCouldNotCheckRule
    : IAnalysisRule
{
    public string RuleId =>
        "PRIVACY_POLICY_DETECTION_UNCERTAIN";

    public IEnumerable<Finding> Evaluate(
        ScanAnalysisContext context)
    {
        var observation = context.PolicyObservation;

        if (observation is null)
            yield break;

        if (observation.DetectionStatus !=
            PolicyDetectionStatus.CouldNotCheck)
        {
            yield break;
        }
        
        yield return new Finding(
            RuleId,
            FindingType.ManualReviewRequired,
            "Privacy policy detection could not be completed",
            "The scan could not reliably determine whether a " +
            "privacy policy link is available. No conclusion " +
            "can be drawn about the presence or absence of a " +
            "policy. Manual verification is required.",
            [observation.Id]);
    }
}