namespace GDPRScanner.Domain.Enums.PrivacyPolicies;

/// <summary>
/// Categories that can be identified in a privacy policy.
/// These indicate observed information, not legal compliance.
/// </summary>
public enum PrivacyPolicyAnalysisCategory
{
    DateOrVersion,
    DataSubjectRights,
    LegalBases,
    RetentionPeriod,
    ThirdPartiesOrRecipients,
    InternationalTransfers,
    CookiesAnalyticsAdvertising,
    ContactOrDataProtectionOfficer
}