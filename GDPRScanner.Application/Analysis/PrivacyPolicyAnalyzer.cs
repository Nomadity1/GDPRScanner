using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using System.Text.RegularExpressions;

namespace GDPRScanner.Application.Services.Analysis;

/// <summary>
/// Analyses readable privacy-policy text for supported information categories.
/// The analyzer reports observations only and does not assess legal sufficiency.
/// </summary>
public sealed class PrivacyPolicyAnalyzer : IPrivacyPolicyAnalyzer
{
    // Matches Swedish and English phrases indicating a policy date or version.
    private static readonly Regex DateOrVersionPattern =
        new(
            @"(?im)(
                (?:senast\s+uppdaterad|uppdaterades\s+senast|gäller\s+från|last\s+updated|effective\s+from)
                .{0,30}?
                (?:
                    \d{1,4}[./-]\d{1,2}[./-]\d{2,4}|
                    \d{4}-\d{2}-\d{2}|
                    \d{1,2}\s+
                    (?:januari|februari|mars|april|maj|juni|juli|augusti|september|oktober|november|december)
                    \s+\d{4}
                )
                |
                version\s+\d+(?:\.\d+)+
            )",
            RegexOptions.IgnorePatternWhitespace |
            RegexOptions.CultureInvariant);

    // Matches Swedish and English references to data-subject rights.
    private static readonly Regex DataSubjectRightsPattern =
        new(
            @"(?im)\b(
                rätt\s+till\s+tillgång|
                rätt\s+till\s+rättelse|
                rätt\s+till\s+radering|
                rätt\s+till\s+begränsning|
                rätt\s+till\s+invändning|
                right\s+of\s+access|
                right\s+to\s+rectification|
                right\s+to\s+erasure|
                right\s+to\s+restriction|
                right\s+to\s+object
            )\b.{0,100}",
            RegexOptions.IgnorePatternWhitespace |
            RegexOptions.CultureInvariant);

    private static readonly Regex LegalBasesPattern = CreatePattern(
        "samtycke|avtal|rättslig förpliktelse|berättigat intresse|consent|contract|legal obligation|legitimate interest");

    private static readonly Regex RetentionPattern = CreatePattern(
        "lagringstid|lagringsperiod|spara|sparas|bevaras|raderas efter|så länge|retention|stored|storage period|deleted after");

    private static readonly Regex RecipientsPattern = CreatePattern(
        "tredje part|mottagare|leverantör|personuppgifter delas|third part|recipient|provider|shared with");

    private static readonly Regex TransfersPattern = CreatePattern(
        "utanför eu|utanför ees|internationell överföring|tredje land|outside the eu|outside the eea|international transfer|third country");

    private static readonly Regex CookiesPattern = CreatePattern(
        "cookies|kakor|analytics|analysverktyg|annonser|advertising|tracking|spårning");

    private static readonly Regex ContactPattern = CreatePattern(
        "kontakt|dataskyddsombud|dpo|contact|data protection officer");

    /// <summary>
    /// Analyses all currently supported privacy-policy categories.
    /// </summary>
    public IReadOnlyCollection<PrivacyPolicyAnalysisObservation> Analyze(
        GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);

        // Return one result per supported category, even when the
        // policy text is empty or cannot be analysed.
        return
        [
            AnalyzeCategory(policy, PrivacyPolicyAnalysisCategory.DateOrVersion, DateOrVersionPattern),
            AnalyzeCategory(policy, PrivacyPolicyAnalysisCategory.DataSubjectRights, DataSubjectRightsPattern),
            AnalyzeCategory(policy, PrivacyPolicyAnalysisCategory.LegalBases, LegalBasesPattern),
            AnalyzeCategory(policy, PrivacyPolicyAnalysisCategory.RetentionPeriod, RetentionPattern),
            AnalyzeCategory(policy, PrivacyPolicyAnalysisCategory.ThirdPartiesOrRecipients, RecipientsPattern),
            AnalyzeCategory(policy, PrivacyPolicyAnalysisCategory.InternationalTransfers, TransfersPattern),
            AnalyzeCategory(policy, PrivacyPolicyAnalysisCategory.CookiesAnalyticsAdvertising, CookiesPattern),
            AnalyzeCategory(policy, PrivacyPolicyAnalysisCategory.ContactOrDataProtectionOfficer, ContactPattern)
        ];
    }

    private static Regex CreatePattern(string terms) =>
        new($"(?im)\\b({terms})\\b.{{0,100}}", RegexOptions.CultureInvariant);

    /// <summary>
    /// Analyses one category and preserves matching text as evidence.
    /// </summary>
    private static PrivacyPolicyAnalysisObservation AnalyzeCategory(
        GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy policy,
        PrivacyPolicyAnalysisCategory category,
        Regex pattern)
    {
        // Without readable text, automatic analysis is inconclusive.
        if (string.IsNullOrWhiteSpace(policy.Text))
        {
            return new PrivacyPolicyAnalysisObservation
            {
                PolicyObservationId = policy.ObservationId,
                Category = category,
                Status = PrivacyPolicyAnalysisStatus.ManualReviewRequired
            };
        }

        var match = pattern.Match(policy.Text);

        // A readable policy with no match means this category
        // was not found in the available text.
        if (!match.Success)
        {
            return new PrivacyPolicyAnalysisObservation
            {
                PolicyObservationId = policy.ObservationId,
                Category = category,
                Status = PrivacyPolicyAnalysisStatus.NotFound
            };
        }

        // Preserve the matching text and its location as evidence.
        return new PrivacyPolicyAnalysisObservation
        {
            PolicyObservationId = policy.ObservationId,
            Category = category,
            Status = PrivacyPolicyAnalysisStatus.Found,
            EvidenceText = match.Value.Trim(),
            EvidenceStartIndex = match.Index,
            EvidenceLength = match.Length
        };
    }
}
