using GDPRScanner.Application.Analysis;

using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.PrivacyPolicies;

namespace GDPRScanner.Application.Tests.PrivacyPolicy;

public class DataSubjectRightsRegressionTests
{
    // The reported section uses a list of rights rather than the legal labels "rätt till tillgång" etc.
    private const string ReportedSection = """
        Vilka rättigheter har den vars personuppgifter behandlas av oss?

        Yellow Pad AB, med organisationsnummer 559373-1788, är personuppgiftsansvarig för all dess personuppgiftsbehandling. Det innebär att vi ansvarar för att personuppgifter behandlas korrekt och i enlighet med gällande personuppgiftslagstiftning.

        De vars personuppgifter behandlas av oss har rätt att:

        - få veta vilka personuppgifter vi behandlar om denne,
        - begära att felaktiga eller ofullständiga personuppgifter om denne rättas,
        - begära att vi raderar dennes personuppgifter (om exempelvis personuppgifterna inte längre är nödvändiga för ändamålet eller om ett lämnat samtycke återkallas) eller begära att behandlingen av personuppgifterna begränsas,
        - invända mot en viss behandling av dennes personuppgifter, samt
        - under vissa förutsättningar, rätt att få ut sådana personuppgifter som tillhandahållit i ett maskinläsbart format och överfara dessa till en annan personuppgiftsansvarig.

        Den som har invändningar eller synpunkter på vår personuppgiftsbehandling har rätt att kontakta eller lämna in klagomål hos Integritetsskyddsmyndigheten som är tillsynsmyndighet för vår personuppgiftsbehandling.

        Vid frågor eller klagomål på vår personuppgiftsbehandling eller begäran om utövande av rättigheter enligt ovan, vänligen kontakta oss via e-post på info@yellowpad.se.
        """;

    private static PrivacyPolicyAnalysisObservation Analyze(string text) =>
        new PrivacyPolicyAnalyzer().Analyze(new GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy { ObservationId = Guid.NewGuid(), Text = text })
            .Single(value => value.Category == PrivacyPolicyAnalysisCategory.DataSubjectRights);

    [Theory]
    [InlineData("lines")]
    [InlineData("flat")]
    [InlineData("nbsp")]
    public void ReportedPolicySection_IsFound_WithEvidenceFromRightsDescription(string layout)
    {
        var text = layout == "flat" ? ReportedSection.Replace("\n", " ")
            : layout == "nbsp" ? ReportedSection.Replace(' ', '\u00a0') : ReportedSection;

        var result = Analyze(text);

        Assert.Equal(PrivacyPolicyAnalysisStatus.Found, result.Status);
        Assert.NotNull(result.EvidenceText);
        Assert.NotNull(result.EvidenceStartIndex);
        Assert.NotNull(result.EvidenceLength);
        Assert.Equal(text.Substring(result.EvidenceStartIndex.Value, result.EvidenceLength.Value).Trim(), result.EvidenceText);
        Assert.Contains("personuppgifter", result.EvidenceText);
        Assert.True(result.EvidenceStartIndex.Value > text.IndexOf(layout == "nbsp" ? "har\u00a0rätt\u00a0att:" : "har rätt att:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Du har rätt att få veta vilka personuppgifter vi behandlar om dig.")]
    [InlineData("De vars personuppgifter behandlas av oss har rätt att:\n• få veta vilka personuppgifter vi behandlar om denne.")]
    [InlineData("Du kan begära att felaktiga eller ofullständiga personuppgifter om dig rättas.")]
    [InlineData("Du kan begära att vi raderar dina personuppgifter.")]
    [InlineData("Du kan begära att behandlingen av dina personuppgifter begränsas.")]
    [InlineData("Du kan invända mot en viss behandling av dina personuppgifter.")]
    [InlineData("Du har rätt att få ut dina personuppgifter i ett maskinläsbart format.")]
    [InlineData("Du har rätt till tillgång och rättelse av dina uppgifter.")]
    [InlineData("You have the right of access to your personal data.")]
    [InlineData("You have the right to erasure of your personal data.")]
    public void ExplicitRightsDescriptions_AreFound(string text)
    {
        Assert.Equal(PrivacyPolicyAnalysisStatus.Found, Analyze(text).Status);
    }

    [Theory]
    [InlineData("Vilka rättigheter har den vars personuppgifter behandlas av oss?")]
    [InlineData("Den registrerades rättigheter")]
    [InlineData("Kontakt | Rättigheter | Integritetspolicy")]
    [InlineData("Du har rätt att returnera din beställning.")]
    [InlineData("Vi raderar personuppgifter automatiskt efter tolv månader.")]
    [InlineData("Vi behandlar personuppgifter för att skicka nyhetsbrev.")]
    public void HeadingOrUnrelatedTextAlone_DoesNotConfirmRightsInformation(string text)
    {
        var result = Analyze(text);
        Assert.Equal(PrivacyPolicyAnalysisStatus.NotFound, result.Status);
        Assert.Null(result.EvidenceText);
        Assert.Null(result.EvidenceStartIndex);
        Assert.Null(result.EvidenceLength);
    }

    [Fact]
    public void EmptyPolicy_RemainsInconclusive()
    {
        Assert.Equal(PrivacyPolicyAnalysisStatus.ManualReviewRequired, Analyze(" ").Status);
    }
}
