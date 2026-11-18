
using GDPRScanner.Application.Rules.Forms;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;
using Xunit;

namespace GDPRScanner.Application.Tests.Rules.Forms;

public class UnclearPrivacyInformationRuleTests
{
    private readonly UnclearPrivacyInformationRule _rule = new();

    [Fact]
    public void Evaluate_WhenPrivacyInformationAssociationIsUnclear_ReturnsManualReviewRequired()
    {
        // Arrange
        var formId = Guid.NewGuid();

        var context = CreateContext(
            new FormObservation
            {
                FormId = formId,
                PrivacyInformationCheckCompleted = true,
                AssociationIsUnclear = true
            });

        // Act
        var findings = _rule.Evaluate(context);

        // Assert
        var finding = Assert.Single(findings);

        Assert.Equal("FORM-003", finding.RuleId);
        Assert.Equal(FindingType.ManualReviewRequired, finding.Type);
        Assert.Equal(
            "Privacy information association is unclear",
            finding.Title);

        Assert.Contains(
            formId,
            finding.SupportingObservationIds);
    }

    [Fact]
    public void Evaluate_WhenAssociationIsClear_ReturnsNoFinding()
    {
        // Arrange
        var context = CreateContext(
            new FormObservation
            {
                PrivacyInformationCheckCompleted = true,
                AssociationIsUnclear = false
            });

        // Act
        var findings = _rule.Evaluate(context);

        // Assert
        Assert.Empty(findings);
    }

    [Fact]
    public void Evaluate_WhenPrivacyInformationCheckIsNotCompleted_ReturnsNoFinding()
    {
        // Arrange
        var context = CreateContext(
            new FormObservation
            {
                PrivacyInformationCheckCompleted = false,
                AssociationIsUnclear = true
            });

        // Act
        var findings = _rule.Evaluate(context);

        // Assert
        Assert.Empty(findings);
    }

    [Fact]
    public void Evaluate_WhenFormIdIsEmpty_IgnoresForm()
    {
        // Arrange
        var context = CreateContext(
            new FormObservation
            {
                FormId = Guid.Empty,
                PrivacyInformationCheckCompleted = true,
                AssociationIsUnclear = true
            });

        // Act
        var findings = _rule.Evaluate(context);

        // Assert
        Assert.Empty(findings);
    }

    [Fact]
    public void Evaluate_WhenMultipleFormsHaveUnclearAssociations_ReturnsOneFindingPerForm()
    {
        // Arrange
        var firstFormId = Guid.NewGuid();
        var secondFormId = Guid.NewGuid();

        var context = CreateContext(
            new FormObservation
            {
                FormId = firstFormId,
                PrivacyInformationCheckCompleted = true,
                AssociationIsUnclear = true
            },
            new FormObservation
            {
                FormId = secondFormId,
                PrivacyInformationCheckCompleted = true,
                AssociationIsUnclear = true
            });

        // Act
        var findings = _rule.Evaluate(context);

        // Assert
        Assert.Equal(2, findings.Count);

        Assert.Contains(
            findings,
            finding => finding.SupportingObservationIds.Contains(firstFormId));

        Assert.Contains(
            findings,
            finding => finding.SupportingObservationIds.Contains(secondFormId));
    }

    [Fact]
    public void Evaluate_WhenContextIsNull_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => _rule.Evaluate(null!));
    }

    private static ScanAnalysisContext CreateContext(
        params FormObservation[] forms)
    {
        var context = new ScanAnalysisContext();
        context.AddFormObservations(forms);

        return context;
    }
}
