using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Rules.Consent;

public sealed class PassiveConsentWordingRule : IConsentAnalysisRule
{
    public string RuleId => "CONSENT-BANNER-001";

    public IEnumerable<Finding> Evaluate(ConsentAnalysisInput input)
    {
        var banner = input.Context.ConsentObservation;
        if (banner?.DetectionStatus != ConsentDetectionStatus.Detected || !banner.PassiveConsentWordingDetected)
            yield break;

        yield return new Finding(
            RuleId,
            FindingType.ManualReviewRequired,
            "The banner appears to treat continued use as consent",
            "PTS guidance calls for an active choice before non-essential cookies are used. " +
            "Review the banner wording and check when those cookies are activated.",
            [banner.Id]);
    }
}
