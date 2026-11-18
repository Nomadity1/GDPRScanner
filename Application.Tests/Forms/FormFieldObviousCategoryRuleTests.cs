
using GDPRScanner.Application.Rules.Forms;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Enums.Forms;

namespace GDPRScanner.Application.Tests.Rules.Forms;

public class FormFieldObviousCategoryRuleTests
{
    private readonly FormFieldObviousCategoryRule _rule = new();

    [Theory]
    [InlineData(FormFieldCategory.Name)]
    [InlineData(FormFieldCategory.Email)]
    [InlineData(FormFieldCategory.Phone)]
    [InlineData(FormFieldCategory.Address)]
    public void Evaluate_ShouldReturnObservedFinding_WhenFieldHasObviousCategory(
        FormFieldCategory category)
    {
        // Arrange
        var field = CreateField(category);
        var context = CreateContext(field);

        // Act
        var result = _rule.Evaluate(context);

        // Assert
        var finding = Assert.Single(result);

        Assert.Equal("FORM-004", finding.RuleId);
        Assert.Equal(FindingType.Observed, finding.Type);
        Assert.Contains(field.FormFieldId, finding.SupportingObservationIds);
    }

    [Theory]
    [InlineData(FormFieldCategory.FreeText)]
    [InlineData(FormFieldCategory.Unknown)]
    public void Evaluate_ShouldReturnNoFinding_WhenFieldDoesNotHaveObviousCategory(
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
    public void Evaluate_ShouldReturnOneFinding_WhenFormContainsMultipleObviousCategories()
    {
        // Arrange
        var nameField = CreateField(FormFieldCategory.Name);
        var emailField = CreateField(FormFieldCategory.Email);
        var phoneField = CreateField(FormFieldCategory.Phone);

        var context = CreateContext(nameField, emailField, phoneField);

        // Act
        var result = _rule.Evaluate(context);

        // Assert
        var finding = Assert.Single(result);

        Assert.Equal("FORM-004", finding.RuleId);
        Assert.Equal(FindingType.Observed, finding.Type);

        Assert.Equal(
            3,
            finding.SupportingObservationIds.Count());
    }

    [Fact]
    public void Evaluate_ShouldIgnoreFieldsWithEmptyId()
    {
        // Arrange
        var field = new FormFieldObservation
        {
            FormFieldId = Guid.Empty,
            Category = FormFieldCategory.Email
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
            Category = FormFieldCategory.Email
        };

        var duplicateField = new FormFieldObservation
        {
            FormFieldId = fieldId,
            Category = FormFieldCategory.Email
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
        var firstField = CreateField(FormFieldCategory.Name);
        var secondField = CreateField(FormFieldCategory.Email);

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
