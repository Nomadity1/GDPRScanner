using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using PolicyDocument = GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy;
using GDPRScanner.Application.Services.Analysis;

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

    [Theory]
    [InlineData(PrivacyPolicyAnalysisCategory.LegalBases, "berättigat intresse")]
    [InlineData(PrivacyPolicyAnalysisCategory.RetentionPeriod, "lagringstid")]
    [InlineData(PrivacyPolicyAnalysisCategory.ThirdPartiesOrRecipients, "tredje part")]
    [InlineData(PrivacyPolicyAnalysisCategory.InternationalTransfers, "utanför EU")]
    [InlineData(PrivacyPolicyAnalysisCategory.CookiesAnalyticsAdvertising, "cookies")]
    [InlineData(PrivacyPolicyAnalysisCategory.ContactOrDataProtectionOfficer, "dataskyddsombud")]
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
}
