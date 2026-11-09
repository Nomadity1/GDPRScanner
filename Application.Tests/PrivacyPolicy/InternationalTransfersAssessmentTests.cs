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

    [Theory]
    [InlineData("Överföring av dina personuppgifter till tredje land", "Vi överför inte dina personuppgifter utanför EU/EES.")]
    [InlineData("International transfers", "We may transfer your personal data to providers in other countries.")]
    public void TransferHeading_IncludesFollowingParagraphWithAccurateSourceRange(string heading, string paragraph)
    {
        var text = "Policy introduction.\n" + heading + "\n\n" + paragraph + "\n\nOther unrelated section.";
        var result = Analyze(text);

        Assert.Equal(PrivacyPolicyAnalysisStatus.Found, result.Status);
        Assert.Contains(heading, result.EvidenceText);
        Assert.Contains(paragraph, result.EvidenceText);
        Assert.DoesNotContain("Other unrelated section", result.EvidenceText);
        Assert.Equal(heading + "\n\n" + paragraph,
            text.Substring(result.EvidenceStartIndex!.Value, result.EvidenceLength!.Value));
    }

    [Theory]
    [InlineData("Överföring av personuppgifter till tredje land")]
    [InlineData("Överföring av personuppgifter till tredje land\n\nCookies\nVi använder cookies.")]
    public void HeadingWithoutRelevantParagraph_DoesNotInventTransferEvidence(string text)
    {
        var result = Analyze(text);
        Assert.Equal("Överföring av personuppgifter till tredje land", result.EvidenceText);
    }

    [Fact]
    public void LongTransferParagraph_IsBoundedWithoutLosingNegativeWording()
    {
        var text = "International transfers\n\nWe do not transfer personal data abroad. " +
            string.Concat(Enumerable.Repeat("Further details about personal data processing. ", 30));
        var result = Analyze(text);
        Assert.Contains("We do not transfer personal data abroad.", result.EvidenceText);
        Assert.InRange(result.EvidenceLength!.Value, 1, 700);
        Assert.Equal(text[..result.EvidenceLength.Value].Trim(), result.EvidenceText);
        Assert.Equal(' ', text[result.EvidenceLength.Value]);
    }

    [Fact]
    public void RepeatedHeadingInTableOfContents_PrefersActualSection()
    {
        const string heading = "Överföring av dina personuppgifter till tredje land";
        const string paragraph = "SLU kan överföra personuppgifter till tredje land inom ramen för sin verksamhet.";
        var text = heading + "\n\nDina rättigheter enligt dataskyddsförordningen\n\n" +
            "En annan del av policyn.\n\n" + heading + "\n\n" + paragraph;

        var result = Analyze(text);

        Assert.Equal(heading + "\n\n" + paragraph, result.EvidenceText);
        Assert.Equal(text.LastIndexOf(heading, StringComparison.Ordinal), result.EvidenceStartIndex);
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
