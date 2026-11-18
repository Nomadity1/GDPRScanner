
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Tests.Forms;

public class FormRulesEngineTests
{
    private static readonly Guid ObservationId1 =
        Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid ObservationId2 =
        Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static Finding CreateFinding(
        string ruleId,
        params Guid[] observationIds)
    {
        return new Finding(
            ruleId,
            FindingType.Observed,
            "Test finding",
            "Test description",
            observationIds);
    }

    private static ScanAnalysisContext CreateContext()
    {
        return new ScanAnalysisContext();
    }

    private sealed class FakeFormRule : IFormAnalysisRule
    {
        private readonly IReadOnlyCollection<Finding> _findings;

        public FakeFormRule(params Finding[] findings)
        {
            _findings = findings;
        }

        public IReadOnlyCollection<Finding> Evaluate(
            ScanAnalysisContext context)
        {
            return _findings;
        }
    }

    [Fact]
    public void Evaluate_WhenRulesReturnFindings_ReturnsAllFindings()
    {
        // Arrange
        var finding1 = CreateFinding("FORM-001", ObservationId1);
        var finding2 = CreateFinding("FORM-002", ObservationId2);

        var engine = new FormRulesEngine(
        [
            new FakeFormRule(finding1),
            new FakeFormRule(finding2)
        ]);

        var context = CreateContext();

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Contains(finding1, result);
        Assert.Contains(finding2, result);
    }

    [Fact]
    public void Evaluate_WhenFindingsAreCreated_AddsThemToContext()
    {
        // Arrange
        var finding = CreateFinding("FORM-001", ObservationId1);
        var engine = new FormRulesEngine(
            [new FakeFormRule(finding)]);

        var context = CreateContext();

        // Act
        engine.Evaluate(context);

        // Assert
        Assert.Single(context.Findings);
        Assert.Contains(finding, context.Findings);
    }

    [Fact]
    public void Evaluate_WhenFindingAlreadyExists_DoesNotAddDuplicate()
    {
        // Arrange
        var existingFinding =
            CreateFinding("FORM-001", ObservationId1);

        var context = CreateContext();
        context.AddFindings([existingFinding]);

        var duplicate =
            CreateFinding("FORM-001", ObservationId1);

        var engine = new FormRulesEngine(
            [new FakeFormRule(duplicate)]);

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Empty(result);
        Assert.Single(context.Findings);
    }

    [Fact]
    public void Evaluate_WhenRulesReturnSameFinding_DoesNotAddDuplicate()
    {
        // Arrange
        var finding1 =
            CreateFinding("FORM-001", ObservationId1);

        var finding2 =
            CreateFinding("FORM-001", ObservationId1);

        var engine = new FormRulesEngine(
        [
            new FakeFormRule(finding1),
            new FakeFormRule(finding2)
        ]);

        var context = CreateContext();

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Single(result);
        Assert.Single(context.Findings);
    }

    [Fact]
    public void Evaluate_WhenObservationIdsHaveDifferentOrder_DoesNotAddDuplicate()
    {
        // Arrange
        var existingFinding =
            CreateFinding("FORM-001", ObservationId1, ObservationId2);

        var context = CreateContext();
        context.AddFindings([existingFinding]);

        var duplicateWithDifferentOrder =
            CreateFinding("FORM-001", ObservationId2, ObservationId1);

        var engine = new FormRulesEngine(
            [new FakeFormRule(duplicateWithDifferentOrder)]);

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Empty(result);
        Assert.Single(context.Findings);
    }

    [Fact]
    public void Evaluate_WhenRulesReturnNoFindings_ReturnsEmptyCollection()
    {
        // Arrange
        var engine = new FormRulesEngine(
            [new FakeFormRule()]);

        var context = CreateContext();

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Empty(result);
        Assert.Empty(context.Findings);
    }

    [Fact]
    public void Evaluate_WhenCalledAgain_DoesNotAddExistingFindingsAgain()
    {
        // Arrange
        var finding = CreateFinding("FORM-001", ObservationId1);

        var engine = new FormRulesEngine(
            [new FakeFormRule(finding)]);

        var context = CreateContext();

        // Act
        var firstResult = engine.Evaluate(context);
        var secondResult = engine.Evaluate(context);

        // Assert
        Assert.Single(firstResult);
        Assert.Empty(secondResult);
        Assert.Single(context.Findings);
    }

    [Fact]
    public void Evaluate_WhenContextIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        var engine = new FormRulesEngine([]);

        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => engine.Evaluate(null!));
    }

    [Fact]
    public void Constructor_WhenRulesIsNull_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => new FormRulesEngine(null!));
    }
}
