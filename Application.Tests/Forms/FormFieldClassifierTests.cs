using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Enums.Forms;

namespace GDPRScanner.Application.Tests.Forms;

public class FormFieldClassifierTests
{
    private readonly FormFieldClassifier _classifier = new();

    [Theory]
    [InlineData("email", null, FormFieldCategory.Email)]
    [InlineData("tel", null, FormFieldCategory.Phone)]
    [InlineData(null, "firstname", FormFieldCategory.Name)]
    [InlineData(null, "address", FormFieldCategory.Address)]
    [InlineData("textarea", null, FormFieldCategory.FreeText)]
    [InlineData("text", "unrelated", FormFieldCategory.Unknown)]
    public void Classify_ReturnsMatchingCategory(string? type, string? fieldName, FormFieldCategory expected)
    {
        var field = new FormFieldObservation { Type = type, FieldName = fieldName };

        Assert.Equal(expected, _classifier.Classify(field).Category);
    }

    [Fact]
    public void Classify_UsesFirstMatchingCategory()
    {
        var field = new FormFieldObservation { Type = "email", FieldName = "phone" };

        Assert.Equal(FormFieldCategory.Email, _classifier.Classify(field).Category);
    }

    [Fact]
    public void Classify_ThrowsForNullField()
    {
        Assert.Throws<ArgumentNullException>(() => _classifier.Classify(null!));
    }
}
