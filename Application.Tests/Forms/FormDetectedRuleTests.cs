
using GDPRScanner.Application.Rules.Forms;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;
using Xunit;

namespace GDPRScanner.Application.Tests.Forms;

public class FormDetectedRuleTests
{
    private readonly FormDetectedRule _rule = new();

    [Fact]
    public void Evaluate_WhenOneFormExists_ReturnsOneFinding()
    {
        // Arrange
        var formId = Guid.NewGuid();
        var context = CreateContext(
            new FormObservation { FormId = formId });

        // Act
        var findings = _rule.Evaluate(context);

        // Assert
        var finding = Assert.Single(findings);

        Assert.Equal("FORM-001", finding.RuleId);
        Assert.Equal(FindingType.Observed, finding.Type);
        Assert.Equal("Form detected", finding.Title);
        Assert.Contains(formId, finding.SupportingObservationIds);
    }

    [Fact]
    public void Evaluate_WhenMultipleFormsExist_ReturnsOneFindingPerForm()
    {
        // Arrange
        var firstFormId = Guid.NewGuid();
        var secondFormId = Guid.NewGuid();

        var context = CreateContext(
            new FormObservation { FormId = firstFormId },
            new FormObservation { FormId = secondFormId });

        // Act
        var findings = _rule.Evaluate(context);

        // Assert
        Assert.Equal(2, findings.Count);
        Assert.Contains(findings, f =>
            f.SupportingObservationIds.Contains(firstFormId));
        Assert.Contains(findings, f =>
            f.SupportingObservationIds.Contains(secondFormId));
    }

    [Fact]
    public void Evaluate_WhenNoFormsExist_ReturnsEmptyCollection()
    {
        // Arrange
        var context = CreateContext();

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
            new FormObservation { FormId = Guid.Empty });

        // Act
        var findings = _rule.Evaluate(context);

        // Assert
        Assert.Empty(findings);
    }

    [Fact]
    public void Evaluate_WhenDuplicateFormIdsExist_ReturnsOnlyOneFinding()
    {
        // Arrange
        var formId = Guid.NewGuid();

        var context = CreateContext(
            new FormObservation { FormId = formId },
            new FormObservation { FormId = formId });

        // Act
        var findings = _rule.Evaluate(context);

        // Assert
        var finding = Assert.Single(findings);

        Assert.Contains(formId, finding.SupportingObservationIds);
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
