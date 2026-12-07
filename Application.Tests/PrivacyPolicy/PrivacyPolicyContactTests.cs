using GDPRScanner.Application.Analysis;

using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.PrivacyPolicies;

namespace GDPRScanner.Application.Tests.PrivacyPolicy;

public class PrivacyPolicyContactTests
{
    private static PrivacyPolicyAnalysisObservation Analyze(string text) =>
        new PrivacyPolicyAnalyzer().Analyze(new GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy
            { Text = text, ObservationId = Guid.NewGuid() })
            .Single(value => value.Category == PrivacyPolicyAnalysisCategory.ContactOrDataProtectionOfficer);

    [Theory]
    [InlineData("Vid frågor eller klagomål på vår personuppgiftsbehandling eller begäran om utövande av rättigheter enligt ovan, vänligen kontakta oss via e-post på info@yellowpad.se.", "info@yellowpad.se")]
    [InlineData("For questions, complaints, or requests regarding our data processing or to exercise your rights, please contact us via email at info@yellowpad.se.", "info@yellowpad.se")]
    [InlineData("Kontakta vårt dataskyddsombud på dpo@example.com.", "dataskyddsombud")]
    [InlineData("Contact our data protection officer at dpo@example.com.", "data protection officer")]
    [InlineData("For privacy questions, contact us at privacy@example.com.", "privacy@example.com")]
    // Adding cases with less explicit contact details
    [InlineData("Dataskyddsombud: telefon +46 70 123 45 67.", "+46 70 123 45 67")]
    [InlineData("Kontakta vårt dataskyddsombud för frågor om personuppgifter.", "dataskyddsombud")]
    [InlineData("Contact our data protection officer for privacy matters.", "data protection officer")]
    [InlineData("You can reach the privacy officer regarding personal data.", "privacy officer")]
    public void ContactDetails_AreFound_InsteadOfEarlierMenuLabel(string sentence, string detail)
    {
        var text = "Kontakt\nContact\nOm oss\n\n" + sentence;
        var result = Analyze(text);
        Assert.Equal(PrivacyPolicyAnalysisStatus.Found, result.Status);
        Assert.Contains(detail, result.EvidenceText, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(result.EvidenceStartIndex);
        Assert.NotNull(result.EvidenceLength);
        Assert.Equal(
            text.Substring(result.EvidenceStartIndex.Value, result.EvidenceLength.Value).Trim(),
            result.EvidenceText,
            ignoreCase: true);
        Assert.True(result.EvidenceStartIndex.Value >= text.IndexOf(sentence, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Kontakt")]
    [InlineData("Contact")]
    [InlineData("Kontakt | Om oss | Integritetspolicy")]
    [InlineData("Contact us")] // Added a more generic English version
    [InlineData("Information om dataskyddsombud finns i policyn.")]
    [InlineData("We have a data protection officer.")]
    [InlineData("Contact sales at sales@example.com.")]
    [InlineData("Integritetspolicy\nKontakt\ninfo@example.com")]
    public void MenuOrHeadingAlone_DoesNotConfirmPrivacyContactDetails(string text)
    {
        var result = Analyze(text);
        Assert.Equal(PrivacyPolicyAnalysisStatus.NotFound, result.Status);
        Assert.Null(result.EvidenceText);
    }
}
