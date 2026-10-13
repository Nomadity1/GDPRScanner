using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Abstractions;

// <summary>
// Analyses readable privacy-policy text and returns observations
// for the supported privacy categories.
// </summary>
public interface IPrivacyPolicyAnalyzer
{
    IReadOnlyCollection<PrivacyPolicyAnalysisObservation> Analyze(
        PrivacyPolicy policy);
}