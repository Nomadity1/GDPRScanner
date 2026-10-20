namespace GDPRScanner.Domain.Enums.PrivacyPolicies;

/// <summary>
/// Describes what could be determined about one privacy-policy category.
/// </summary>
public enum PrivacyPolicyAnalysisStatus
{
    Found,
    NotFound,
    ManualReviewRequired
}