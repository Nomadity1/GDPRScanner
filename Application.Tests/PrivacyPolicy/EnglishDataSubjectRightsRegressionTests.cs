using GDPRScanner.Application.Analysis;

using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.PrivacyPolicies;

namespace GDPRScanner.Application.Tests.PrivacyPolicy;

public class EnglishDataSubjectRightsRegressionTests
{
    private const string ReportedSection = """
        What rights do the individuals have when we process their data?

        Yellow Pad AB, with organisational number 559373-1788, is data controller for all its personal data processing. This means that we are responsible for ensuring that personal data is processed correctly and in accordance with applicable data protection legislation.

        Individuals whose personal data we process have the right to:

        - Access the personal data we process about them,
        - Request correction of inaccurate or incomplete data,
        - Request deletion of their data (e.g., if it is no longer needed for its purpose or if consent is withdrawn) or request restriction of processing,
        - Object to specific processing activities, and
        - Under certain conditions, receive their personal data in a machine-readable format and transfer it to another data controller.

        Anyone with objections or concerns about our data processing has the right to contact or lodge a complaint with the Swedish Authority for Privacy Protection (Integritetsskyddsmyndigheten), the supervisory authority for data protection.

        For questions, complaints, or requests regarding our data processing or to exercise your rights, please contact us via email at info@yellowpad.se.
        """;

    private static PrivacyPolicyAnalysisObservation Analyze(string text) =>
        new PrivacyPolicyAnalyzer().Analyze(new GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy
            { ObservationId = Guid.NewGuid(), Text = text })
            .Single(value => value.Category == PrivacyPolicyAnalysisCategory.DataSubjectRights);

    [Theory]
    [InlineData("lines")]
    [InlineData("flat")]
    [InlineData("nbsp")]
    public void EnglishPolicySection_IsFound_WithOriginalEvidenceOffsets(string layout)
    {
        var text = layout == "flat" ? ReportedSection.Replace("\n", " ")
            : layout == "nbsp" ? ReportedSection.Replace(' ', '\u00a0') : ReportedSection;
        var result = Analyze(text);

        Assert.Equal(PrivacyPolicyAnalysisStatus.Found, result.Status);
        Assert.NotNull(result.EvidenceText);
        Assert.NotNull(result.EvidenceStartIndex);
        Assert.NotNull(result.EvidenceLength);
        Assert.Equal(text.Substring(result.EvidenceStartIndex.Value, result.EvidenceLength.Value).Trim(), result.EvidenceText);
        Assert.Contains("Access", result.EvidenceText);
        Assert.DoesNotContain("What rights", result.EvidenceText);
    }

    [Theory]
    [InlineData("You have the right to access your personal data.")]
    [InlineData("You have the right to:\n• Access the personal data we process about you.")]
    [InlineData("Request correction of inaccurate or incomplete data.")]
    [InlineData("Request deletion of their data.")]
    [InlineData("You can request restriction of processing.")]
    [InlineData("Object to specific processing activities.")]
    [InlineData("Under certain conditions, receive their personal data in a machine-readable format and transfer it to another data controller.")]
    [InlineData("You have the right to rectification of your personal data.")]
    public void EnglishPlainLanguageRights_AreFound(string text)
    {
        Assert.Equal(PrivacyPolicyAnalysisStatus.Found, Analyze(text).Status);
    }

    [Theory]
    [InlineData("What rights do the individuals have when we process their data?")]
    [InlineData("Your rights")]
    [InlineData("Contact | Data-subject rights | Privacy policy")]
    [InlineData("You have the right to return your order.")]
    [InlineData("Contact us to request correction of your invoice.")]
    [InlineData("We delete personal data after twelve months.")]
    public void EnglishHeadingOrUnrelatedTextAlone_DoesNotConfirmRightsInformation(string text)
    {
        var result = Analyze(text);
        Assert.Equal(PrivacyPolicyAnalysisStatus.NotFound, result.Status);
        Assert.Null(result.EvidenceText);
        Assert.Null(result.EvidenceStartIndex);
        Assert.Null(result.EvidenceLength);
    }
}
