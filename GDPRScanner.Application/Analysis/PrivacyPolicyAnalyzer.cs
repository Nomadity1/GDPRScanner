using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using System.Text.RegularExpressions;

namespace GDPRScanner.Application.Analysis;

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

    // Match descriptions of rights, including Swedish and English everyday wording and lists.
    // Found means relevant text was identified, not that all required rights are covered.
    // Match the original text so evidence offsets remain correct for the source link.
    private static readonly Regex DataSubjectRightsPattern =
        new(
            @"(?im)\b(
                rätt\s+till\s+tillgång|
                rätt\s+till\s+rättelse|
                rätt\s+till\s+radering|
                rätt\s+till\s+begränsning|
                rätt\s+till\s+invändning|
                # Plain-language rights may follow a colon and an HTML list item.
                # Require an actual rights description; a rights heading alone is not enough.
                rätt\s+att\s*:?\s*(?:[-•*]\s*)?
                (?:
                    få\s+veta\s+vilka\s+personuppgifter|
                    få\s+tillgång\s+till\s+(?:(?:dina|era|sina)\s+)?personuppgifter|
                    få\s+ut\s+[^.!?\r\n]{0,50}?\bpersonuppgifter
                )|
                # Keep these phrases within a bounded sentence fragment containing personal data.
                begära\s+att\s+[^.!?\r\n]{0,100}?\bpersonuppgifter\b
                    [^.!?\r\n]{0,60}?\b(?:rättas|raderas|begränsas)|
                begära\s+att\s+(?:vi\s+)?(?:raderar|rättar)\s+
                    [^.!?\r\n]{0,50}?\bpersonuppgifter|
                invända\s+mot\s+[^.!?\r\n]{0,100}?\bbehandling(?:en)?\b
                    [^.!?\r\n]{0,60}?\bpersonuppgifter|
                # English policies also describe rights using everyday verbs and bullet lists.
                # Require access to personal data, not just the words right to or a rights heading.
                right\s+to\s*:?\s*(?:[-•*]\s*)?access\s+
                    (?:(?:the|your|their|my)\s+)?personal\s+data|
                request\s+(?:correction|rectification)\s+of\s+
                    (?:inaccurate|incomplete)(?:\s+or\s+(?:inaccurate|incomplete))?\s+(?:personal\s+)?data|
                request\s+(?:deletion|erasure)\s+of\s+
                    (?:(?:your|their|my)\s+)?(?:personal\s+)?data|
                request\s+restriction\s+of\s+processing|
                object\s+to\s+(?:(?:the|specific|certain)\s+)?processing\s+
                    (?:activities|of\s+(?:(?:your|their|my)\s+)?personal\s+data)|
                receive\s+(?:(?:your|their|my)\s+)?personal\s+data\s+in\s+a\s+
                    machine[-\s]readable\s+format|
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

    // Retain the surrounding sentence so evidence does not drop a preceding no/inte.
    // A match records information about transfers, not proof that transfers occur or are lawful.
    private static readonly Regex TransfersPattern = new(
        @"(?im)[^.!?\r\n]{0,250}?\b(?:
            utanför\s+(?:eu|ees)|internationell\s+överföring|tredje\s*land|
            outside\s+(?:the\s+)?(?:eu|eea)|international\s+transfers?|third[-\s]+countr(?:y|ies)
        )\b[^.!?\r\n]{0,250}[.!?]?",
        RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant);

    private static readonly Regex CookiesPattern = CreatePattern(
        "cookies|kakor|analytics|analysverktyg|annonser|advertising|tracking|spårning");

    // A navigation label such as Kontakt/Contact is not evidence of privacy contact details.
    // Require privacy/DPO context and an actual email address or labelled telephone number in the same sentence.
    // Keep the complete contact detail in the evidence rather than returning just a heading.
    private static readonly Regex ContactPattern = new(
        @"(?im)\b
            (?=[^.!?\r\n]{0,400}\b(?:kontakt\w*|contact|e[-\s]?post|mejl|email|e-mail|phone|telefon|dpo|dataskyddsombud)\b)
            [^.!?\r\n]{0,200}?
            \b(?:personuppgifter|personuppgiftsbehandling|dataskydd\w*|integritet\w*|privacy|personal\s+data|data\s+(?:protection|processing)|dpo)\b
            [^.!?\r\n]{0,250}?
            (?:
                [\p{L}\p{N}._%+-]+@[\p{L}\p{N}.-]+\.[\p{L}]{2,}|
                (?:tel(?:efon)?|phone)\s*:?\s*\+?\d[\d\s()-]{5,}\d
            )",
        RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant);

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
        if (category == PrivacyPolicyAnalysisCategory.InternationalTransfers && match.Success)
        {
            // Tables of contents can repeat a section heading before the actual policy text.
            // Prefer the first statement or heading with an explanatory paragraph.
            foreach (Match candidate in pattern.Matches(policy.Text))
            {
                if (!IsTransferHeading(candidate.Value) ||
                    TransferEvidenceEnd(policy.Text, candidate) > candidate.Index + candidate.Length)
                {
                    match = candidate;
                    break;
                }
            }
        }

        // A readable policy with no match means this category
        // was not found in the available text.
        if (!match.Success)
        {
            return new PrivacyPolicyAnalysisObservation
            {
                PolicyObservationId = policy.ObservationId,
                Category = category,
                // Silence cannot establish whether transfers occur or whether this requirement applies.
                // Other categories keep their existing NotFound behavior.
                Status = category == PrivacyPolicyAnalysisCategory.InternationalTransfers
                    ? PrivacyPolicyAnalysisStatus.ManualReviewRequired
                    : PrivacyPolicyAnalysisStatus.NotFound
            };
        }

        // A transfer heading may be followed by the actual explanation in a separate paragraph.
        // Include that paragraph without changing the meaning or losing the original source offsets.
        var evidenceEnd = category == PrivacyPolicyAnalysisCategory.InternationalTransfers
            ? TransferEvidenceEnd(policy.Text, match)
            : match.Index + match.Length;

        // Preserve the matching text and its location as evidence.
        return new PrivacyPolicyAnalysisObservation
        {
            PolicyObservationId = policy.ObservationId,
            Category = category,
            Status = PrivacyPolicyAnalysisStatus.Found,
            EvidenceText = policy.Text[match.Index..evidenceEnd].Trim(),
            EvidenceStartIndex = match.Index,
            EvidenceLength = evidenceEnd - match.Index
        };
    }

    private static int TransferEvidenceEnd(string text, Match match)
    {
        var originalEnd = match.Index + match.Length;
        // Ordinary statements keep their evidence, including negative wording.
        if (!IsTransferHeading(match.Value))
            return originalEnd;

        // Only use the next paragraph. Do not crawl into unrelated later sections.
        var following = Regex.Match(text[originalEnd..],
            @"\A[ \t]*\r?\n(?:[ \t]*\r?\n)*[ \t]*(?<paragraph>[^\r\n]+)",
            RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        var paragraph = following.Groups["paragraph"];
        if (!following.Success || paragraph.Length < 20 ||
            !Regex.IsMatch(paragraph.Value, @"personuppgift|personal\s+data|överför|transfers?",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)) ||
            (paragraph.Length < 80 && paragraph.Value.IndexOfAny(['.', '!', '?']) < 0))
            return originalEnd;

        var end = Math.Min(originalEnd + paragraph.Index + paragraph.Length, match.Index + 700);
        // Keep long excerpts bounded and avoid cutting the last word in half.
        if (end < originalEnd + paragraph.Index + paragraph.Length)
            while (end > originalEnd && !char.IsWhiteSpace(text[end])) end--;
        return end;
    }


    private static bool IsTransferHeading(string value)
    {
        var heading = value.Trim().TrimEnd(':');
        return heading.Length <= 140 && heading.IndexOfAny(['.', '!', '?']) < 0 &&
            Regex.IsMatch(heading,
                @"\A(?:överföring(?:ar)?\b|internationella?\s+överföringar\b|international\s+(?:data\s+)?transfers?\b|transfers?\s+(?:of|to|outside)\b)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }

}
