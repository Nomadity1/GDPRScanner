using GDPRScanner.Application.Analysis;

using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.PrivacyPolicies;

namespace GDPRScanner.Application.Tests.PrivacyPolicy;

public class InternationalTransfersAssessmentTests
{
    private static PrivacyPolicyAnalysisObservation Analyze(string text) =>
        new PrivacyPolicyAnalyzer().Analyze(new GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy
            { ObservationId = Guid.NewGuid(), Text = text })
            .Single(value => value.Category == PrivacyPolicyAnalysisCategory.InternationalTransfers);

    [Theory]
    [InlineData("Vi behandlar personuppgifter för att svara på frågor.")]
    [InlineData("Our service uses an external provider.")]
    [InlineData("")]
    [InlineData(" ")]
    public void NoTransferInformation_RequiresAssessment_NotAMissingRequirement(string text)
    {
        var result = Analyze(text);
        Assert.Equal(PrivacyPolicyAnalysisStatus.ManualReviewRequired, result.Status);
        Assert.Null(result.EvidenceText);
        Assert.Null(result.EvidenceStartIndex);
        Assert.Null(result.EvidenceLength);
    }

    [Theory]
    [InlineData("Vi överför personuppgifter utanför EU/EES.")]
    [InlineData("Vi överför inte personuppgifter utanför EU/EES.")]
    [InlineData("Inga personuppgifter lämnas till tredje land.")]
    [InlineData("We transfer personal data outside the EEA.")]
    [InlineData("We do not transfer personal data outside the EU/EEA.")]
    [InlineData("No international transfers take place.")]
    public void TransferStatements_AreFound_WithoutRemovingNegativeWording(string statement)
    {
        var text = "Policy introduction.\n" + statement;
        var result = Analyze(text);
        Assert.Equal(PrivacyPolicyAnalysisStatus.Found, result.Status);
        Assert.Equal(statement, result.EvidenceText);
        Assert.Equal(text.Substring(result.EvidenceStartIndex!.Value, result.EvidenceLength!.Value).Trim(), result.EvidenceText);
    }

    [Fact]
    public void OtherMissingCategories_KeepTheirExistingStatus()
    {
        var results = new PrivacyPolicyAnalyzer().Analyze(new GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy
            { Text = "En allmän beskrivning av verksamheten." });
        Assert.Equal(PrivacyPolicyAnalysisStatus.NotFound,
            Assert.Single(results, value => value.Category == PrivacyPolicyAnalysisCategory.LegalBases).Status);
    }
}
