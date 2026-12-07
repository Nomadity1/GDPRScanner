using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using PolicyDocument = GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy;
using GDPRScanner.Application.Analysis;

namespace GDPRScanner.Application.Tests.PrivacyPolicy;

public sealed class PrivacyPolicyAnalyzerTests
{
    private readonly PrivacyPolicyAnalyzer _analyzer = new();

    [Fact]
    public void Analyze_FindsSwedishUpdatedDate()
    {
        var policy = new PolicyDocument
        {
            ObservationId = Guid.NewGuid(),
            Text = "Integritetspolicyn senast uppdaterad 2026-10-12."
        };

        var result = _analyzer
            .Analyze(policy)
            .Single(x =>
                x.Category == PrivacyPolicyAnalysisCategory.DateOrVersion);

        Assert.Equal(
            PrivacyPolicyAnalysisCategory.DateOrVersion,
            result.Category);

        Assert.Equal(
            PrivacyPolicyAnalysisStatus.Found,
            result.Status);

        Assert.Contains(
            "senast uppdaterad",
            result.EvidenceText,
            StringComparison.OrdinalIgnoreCase);
    }

    // Test alternative date context formulations
    [Theory]
    [InlineData("Sidan granskad: 2026-10-13")]
    [InlineData("Sidan granskad 2026-10-13")]
    [InlineData("Senast granskad: 2026-10-13")]
    public void Analyze_FindsSwedishReviewedDate(string text)
    {
        // Arrange
        var policy = new PolicyDocument
        {
            ObservationId = Guid.NewGuid(),
            Text = text
        };

        // Act
        var result = _analyzer
            .Analyze(policy)
            .Single(x =>
                x.Category == PrivacyPolicyAnalysisCategory.DateOrVersion);

        // Assert
        Assert.Equal(
            PrivacyPolicyAnalysisStatus.Found,
            result.Status);

        Assert.Contains("2026-10-13", result.EvidenceText);
    }

    [Fact]
    public void Analyze_DoesNotTreatEnglishVersionLinkAsPolicyVersion()
    {
        var policy = new PolicyDocument
        {
            ObservationId = Guid.NewGuid(),
            Text = "English version can be found below."
        };

        var result = _analyzer
            .Analyze(policy)
            .Single(x =>
                x.Category == PrivacyPolicyAnalysisCategory.DateOrVersion);

        Assert.Equal(
            PrivacyPolicyAnalysisStatus.NotFound,
            result.Status);
    }

    [Fact]
    public void Analyze_FindsSwedishDateWithVerbFormAndMonthName()
    {
        var policy = new PolicyDocument
        {
            ObservationId = Guid.NewGuid(),
            Text = "Dataskyddspolicyn uppdaterades senast 1 april 2020."
        };

        var result = _analyzer
            .Analyze(policy)
            .Single(x =>
                x.Category == PrivacyPolicyAnalysisCategory.DateOrVersion);

        Assert.Equal(PrivacyPolicyAnalysisStatus.Found, result.Status);
        Assert.Contains("1 april 2020", result.EvidenceText);
    }

    [Fact]
    public void Analyze_ReturnsNotFoundWhenDateOrVersionIsMissing()
    {
        var policy = new PolicyDocument
        {
            ObservationId = Guid.NewGuid(),
            Text = "Den här policyn beskriver hur personuppgifter behandlas."
        };

        var result = _analyzer
            .Analyze(policy)
            .Single(x =>
                x.Category == PrivacyPolicyAnalysisCategory.DateOrVersion);

        Assert.Equal(
            PrivacyPolicyAnalysisStatus.NotFound,
            result.Status);

        Assert.Null(result.EvidenceText);
    }

    [Fact]
    public void Analyze_ReturnsManualReviewWhenPolicyTextIsEmpty()
    {
        var policy = new PolicyDocument
        {
            ObservationId = Guid.NewGuid(),
            Text = string.Empty
        };

        var result = _analyzer
            .Analyze(policy)
            .Single(x =>
                x.Category == PrivacyPolicyAnalysisCategory.DateOrVersion);

        Assert.Equal(
            PrivacyPolicyAnalysisStatus.ManualReviewRequired,
            result.Status);
    }

    [Fact]
    public void Analyze_FindsDataSubjectRights()
    {
        var policy = new PolicyDocument
        {
            ObservationId = Guid.NewGuid(),
            Text = "Du har rätt till tillgång och rättelse av dina uppgifter."
        };

        var result = _analyzer
            .Analyze(policy)
            .Single(x =>
                x.Category == PrivacyPolicyAnalysisCategory.DataSubjectRights);

        Assert.Equal(
            PrivacyPolicyAnalysisStatus.Found,
            result.Status);

        Assert.Contains(
            "rätt till tillgång",
            result.EvidenceText,
            StringComparison.OrdinalIgnoreCase);
    }

    // Adding test 
    [Fact]
    public void Analyze_WhenPolicyDescribesDataSubjectRightsInPlainLanguage_ReturnsFound()
    {
        // Arrange
        var policy = new PolicyDocument
        {
            Text = """
            Vill du ha tillgång till dina personuppgifter?

            Du har rätt att få tillgång till de personuppgifter om dig
            som Malmö stad behandlar.

            Du kan också begära att dina personuppgifter ska raderas,
            rättas, begränsas eller flyttas samt lämna invändning
            mot behandlingen.
            """
        };

        var analyzer = new PrivacyPolicyAnalyzer();

        // Act
        var result = analyzer.Analyze(policy);

        // Assert
        var rightsResult = Assert.Single(
            result,
            item => item.Category ==
                PrivacyPolicyAnalysisCategory.DataSubjectRights);

        Assert.Equal(
            PrivacyPolicyAnalysisStatus.Found,
            rightsResult.Status);
    }


    [Theory]
    [InlineData(PrivacyPolicyAnalysisCategory.LegalBases, "berättigat intresse")]
    [InlineData(PrivacyPolicyAnalysisCategory.RetentionPeriod, "lagringstid")]
    [InlineData(PrivacyPolicyAnalysisCategory.ThirdPartiesOrRecipients, "tredje part")]
    [InlineData(PrivacyPolicyAnalysisCategory.InternationalTransfers, "utanför EU")]
    [InlineData(PrivacyPolicyAnalysisCategory.CookiesAnalyticsAdvertising, "cookies")]
    public void Analyze_FindsAdditionalPrivacyCategories(
        PrivacyPolicyAnalysisCategory category,
        string phrase)
    {
        var policy = new PolicyDocument
        {
            ObservationId = Guid.NewGuid(),
            Text = $"Information om {phrase} finns i policyn."
        };

        var result = _analyzer
            .Analyze(policy)
            .Single(x => x.Category == category);

        Assert.Equal(PrivacyPolicyAnalysisStatus.Found, result.Status);
        Assert.NotNull(result.EvidenceText);
    }

    [Fact]
    public void Analyze_FindsSwedishRetentionPeriod()
    {
        var policy = new PolicyDocument
        {
            ObservationId = Guid.NewGuid(),
            Text = "Lagringsperiod. Uppgifterna sparas i vår databas så länge som du väljer att ta del av våra nyhetsbrev."
        };

        var result = _analyzer
            .Analyze(policy)
            .Single(x =>
                x.Category == PrivacyPolicyAnalysisCategory.RetentionPeriod);

        Assert.Equal(PrivacyPolicyAnalysisStatus.Found, result.Status);
        Assert.NotNull(result.EvidenceText);
    }

    //  Test for the scenario where the privacy policy references a data protection officer without providing contact details 
    [Fact]
    public void Analyze_WhenPolicyReferencesDataProtectionOfficerWithoutContactDetails_ReturnsFound()
    {
        // Arrange
        var policy = new PolicyDocument
        {
            Text = """
            Om du har frågor om behandlingen av dina personuppgifter -
            kontakta i första hand den förvaltning som inhämtat personuppgifterna.
            Du kan också kontakta Malmö stads dataskyddsombud.
            """
        };

        var analyzer = new PrivacyPolicyAnalyzer();

        // Act
        var result = analyzer.Analyze(policy);

        // Assert
        var contactResult = Assert.Single(
            result,
            item => item.Category ==
                PrivacyPolicyAnalysisCategory.ContactOrDataProtectionOfficer);

        Assert.Equal(
            PrivacyPolicyAnalysisStatus.Found,
            contactResult.Status);

        Assert.Contains(
            "dataskyddsombud",
            contactResult.EvidenceText,
            StringComparison.OrdinalIgnoreCase);
    }
}
