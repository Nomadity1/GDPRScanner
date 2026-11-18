
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Tests.Services.Forms;

public class FormRulesEngineTests
{
    [Fact]
    public void Evaluate_ShouldRunAllRegisteredRules()
    {
        // Arrange
        var observationId = Guid.NewGuid();

        var firstFinding = CreateFinding(
            "FORM-001",
            observationId);

        var secondFinding = CreateFinding(
            "FORM-002",
            observationId);

        var firstRule = new TestRule(firstFinding);
        var secondRule = new TestRule(secondFinding);

        var engine = new FormRulesEngine(
            [firstRule, secondRule]);

        var context = new ScanAnalysisContext();
        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Equal(1, firstRule.CallCount);
        Assert.Equal(1, secondRule.CallCount);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void Evaluate_ShouldAddNewFindingsToContext()
    {
        // Arrange
        var observationId = Guid.NewGuid();

        var finding = CreateFinding(
            "FORM-001",
            observationId);

        var engine = new FormRulesEngine(
            [new TestRule(finding)]);

        var context = new ScanAnalysisContext();
        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Single(result);
        Assert.Contains(finding, context.Findings);
    }

    [Fact]
    public void Evaluate_ShouldNotAddDuplicateFindingsFromDifferentRules()
    {
        // Arrange
        var observationId = Guid.NewGuid();

        var firstFinding = CreateFinding(
            "FORM-001",
            observationId);

        var duplicateFinding = CreateFinding(
            "FORM-001",
            observationId);

        var engine = new FormRulesEngine(
        [
            new TestRule(firstFinding),
            new TestRule(duplicateFinding)
        ]);

        var context = new ScanAnalysisContext();

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Single(result);
        Assert.Single(context.Findings);
    }

    [Fact]
    public void Evaluate_ShouldNotAddFindingThatAlreadyExistsInContext()
    {
        // Arrange
        var observationId = Guid.NewGuid();

        var existingFinding = CreateFinding(
            "FORM-001",
            observationId);

        var newFinding = CreateFinding(
            "FORM-001",
            observationId);

        var engine = new FormRulesEngine(
            [new TestRule(newFinding)]);

        var context = new ScanAnalysisContext();
        context.AddFindings([existingFinding]);

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Empty(result);
        Assert.Single(context.Findings);
    }

    [Fact]
    public void Evaluate_ShouldTreatSupportingObservationIdsAsOrderIndependent()
    {
        // Arrange
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();

        var existingFinding = CreateFinding(
            "FORM-001",
            firstId,
            secondId);

        var duplicateFinding = CreateFinding(
            "FORM-001",
            secondId,
            firstId);

        var engine = new FormRulesEngine(
            [new TestRule(duplicateFinding)]);

        var context = new ScanAnalysisContext();
        context.AddFindings([existingFinding]);

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Empty(result);
        Assert.Single(context.Findings);
    }

    [Fact]
    public void Evaluate_ShouldNotTreatFindingsWithDifferentRuleIdsAsDuplicates()
    {
        // Arrange
        var observationId = Guid.NewGuid();

        var firstFinding = CreateFinding(
            "FORM-001",
            observationId);

        var secondFinding = CreateFinding(
            "FORM-002",
            observationId);

        var engine = new FormRulesEngine(
        [
            new TestRule(firstFinding),
            new TestRule(secondFinding)
        ]);

        var context = new ScanAnalysisContext();

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal(2, context.Findings.Count);
    }

    [Fact]
    public void Evaluate_ShouldReturnEmptyCollection_WhenNoRulesAreRegistered()
    {
        // Arrange
        var engine = new FormRulesEngine(
            Array.Empty<IFormAnalysisRule>());

        var context = new ScanAnalysisContext();

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Empty(result);
        Assert.Empty(context.Findings);
    }

    [Fact]
    public void Evaluate_ShouldReturnEmptyCollection_WhenRulesReturnNoFindings()
    {
        // Arrange
        var engine = new FormRulesEngine(
            [new TestRule()]);

        var context = new ScanAnalysisContext();

        // Act
        var result = engine.Evaluate(context);

        // Assert
        Assert.Empty(result);
        Assert.Empty(context.Findings);
    }

    [Fact]
    public void Evaluate_ShouldThrowArgumentNullException_WhenContextIsNull()
    {
        // Arrange
        var engine = new FormRulesEngine(
            Array.Empty<IFormAnalysisRule>());

        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => engine.Evaluate(null!));
    }

    [Fact]
    public void Constructor_ShouldThrowArgumentNullException_WhenRulesAreNull()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => new FormRulesEngine(null!));
    }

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

    // Simple test implementation of IFormAnalysisRule
    private sealed class TestRule : IFormAnalysisRule
    {
        private readonly IReadOnlyCollection<Finding> _findings;

        public int CallCount { get; private set; }

        public TestRule(params Finding[] findings)
        {
            _findings = findings;
        }

        public IReadOnlyCollection<Finding> Evaluate(
            ScanAnalysisContext context)
        {
            CallCount++;
            return _findings;
        }
    }
}
