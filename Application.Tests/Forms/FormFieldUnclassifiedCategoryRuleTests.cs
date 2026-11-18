
using GDPRScanner.Application.Rules.Forms;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Enums.Forms;

namespace GDPRScanner.Application.Tests.Rules.Forms;

public class FormFieldUnclassifiedCategoryRuleTests
{
    private readonly FormFieldUnclassifiedCategoryRule _rule = new();

    [Theory]
    [InlineData(FormFieldCategory.FreeText)]
    [InlineData(FormFieldCategory.Unknown)]
    public void Evaluate_ShouldReturnManualReviewFinding_WhenFieldHasUnclassifiedCategory(
        FormFieldCategory category)
    {
        // Arrange
        var field = CreateField(category);
        var context = CreateContext(field);

        // Act
        var result = _rule.Evaluate(context);

        // Assert
        var finding = Assert.Single(result);

        Assert.Equal("FORM-005", finding.RuleId);
        Assert.Equal(FindingType.ManualReviewRequired, finding.Type);
        Assert.Contains(field.FormFieldId, finding.SupportingObservationIds);
    }

    [Theory]
    [InlineData(FormFieldCategory.Name)]
    [InlineData(FormFieldCategory.Email)]
    [InlineData(FormFieldCategory.Phone)]
    [InlineData(FormFieldCategory.Address)]
    public void Evaluate_ShouldReturnNoFinding_WhenFieldHasObviousCategory(
        FormFieldCategory category)
    {
        // Arrange
        var context = CreateContext(CreateField(category));

        // Act
        var result = _rule.Evaluate(context);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void Evaluate_ShouldReturnNoFinding_WhenFormHasNoFields()
    {
        // Arrange
        var context = CreateContext();

        // Act
        var result = _rule.Evaluate(context);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void Evaluate_ShouldReturnOneFinding_WhenFormContainsBothUnclassifiedCategories()
    {
        // Arrange
        var freeTextField = CreateField(FormFieldCategory.FreeText);
        var unknownField = CreateField(FormFieldCategory.Unknown);

        var context = CreateContext(freeTextField, unknownField);

        // Act
        var result = _rule.Evaluate(context);

        // Assert
        var finding = Assert.Single(result);

        Assert.Equal("FORM-005", finding.RuleId);
        Assert.Equal(FindingType.ManualReviewRequired, finding.Type);

        Assert.Equal(
            2,
            finding.SupportingObservationIds.Count());
    }

    [Fact]
    public void Evaluate_ShouldIgnoreFieldsWithEmptyId()
    {
        // Arrange
        var field = new FormFieldObservation
        {
            FormFieldId = Guid.Empty,
            Category = FormFieldCategory.Unknown
        };

        var context = CreateContext(field);

        // Act
        var result = _rule.Evaluate(context);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void Evaluate_ShouldIgnoreDuplicateFieldIds()
    {
        // Arrange
        var fieldId = Guid.NewGuid();

        var firstField = new FormFieldObservation
        {
            FormFieldId = fieldId,
            Category = FormFieldCategory.Unknown
        };

        var duplicateField = new FormFieldObservation
        {
            FormFieldId = fieldId,
            Category = FormFieldCategory.Unknown
        };

        var context = CreateContext(firstField, duplicateField);

        // Act
        var result = _rule.Evaluate(context);

        // Assert
        var finding = Assert.Single(result);

        Assert.Single(finding.SupportingObservationIds);
    }

    [Fact]
    public void Evaluate_ShouldReturnOneFindingPerForm()
    {
        // Arrange
        var firstField = CreateField(FormFieldCategory.FreeText);
        var secondField = CreateField(FormFieldCategory.Unknown);

        var firstForm = new FormObservation
        {
            FieldObservations = [firstField]
        };

        var secondForm = new FormObservation
        {
            FieldObservations = [secondField]
        };

        var context = new ScanAnalysisContext();
        context.AddFormObservations([firstForm, secondForm]);

        // Act
        var result = _rule.Evaluate(context);

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void Evaluate_ShouldThrowArgumentNullException_WhenContextIsNull()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => _rule.Evaluate(null!));
    }

    private static FormFieldObservation CreateField(
        FormFieldCategory category)
    {
        return new FormFieldObservation
        {
            FormFieldId = Guid.NewGuid(),
            Category = category
        };
    }

    private static ScanAnalysisContext CreateContext(
        params FormFieldObservation[] fields)
    {
        var form = new FormObservation
        {
            FieldObservations = fields.ToList()
        };

        var context = new ScanAnalysisContext();
        context.AddFormObservations([form]);

        return context;
    }
}
