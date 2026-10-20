using GDPRScanner.Domain.Entities.PrivacyPolicies;

namespace GDPRScanner.Application.Abstractions.PrivacyPolicy;

// <summary>
// Analyses readable privacy-policy text and returns observations
// for the supported privacy categories.
// </summary>
public interface IPrivacyPolicyAnalyzer
{
    IReadOnlyCollection<PrivacyPolicyAnalysisObservation> Analyze(
        GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy policy);
}