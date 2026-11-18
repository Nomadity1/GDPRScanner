
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Enums.Forms;

namespace GDPRScanner.Infrastructure.Tests.Forms;

public class FormFieldClassifierTests
{
    private readonly FormFieldClassifier _classifier = new();

    // --------------------------------------------------
    // EMAIL
    // --------------------------------------------------

    [Theory]
    [InlineData("email", null, null, null, null, null)]
    [InlineData("text", "email", null, null, null, null)]
    [InlineData("text", null, "email", null, null, null)]
    [InlineData("text", null, null, null, null, "E-postadress")]
    [InlineData("text", null, null, null, "Ange din e-post", null)]
    public void Classify_WhenEmailField_ReturnsEmail(
        string? fieldType,
        string? autocomplete,
        string? fieldName,
        string? htmlId,
        string? placeholder,
        string? label)
    {
        // Arrange
        var field = CreateField(
            fieldType,
            autocomplete,
            fieldName,
            htmlId,
            placeholder,
            label);

        // Act
        var result = _classifier.Classify(field);

        // Assert
        Assert.Equal(FormFieldCategory.Email, result);
    }

    // --------------------------------------------------
    // PHONE
    // --------------------------------------------------

    [Theory]
    [InlineData("tel", null, null, null, null, null)]
    [InlineData("text", "tel", null, null, null, null)]
    [InlineData("text", null, "phone", null, null, null)]
    [InlineData("text", null, null, "telephone", null, null)]
    [InlineData("text", null, null, null, null, "Telefonnummer")]
    public void Classify_WhenPhoneField_ReturnsPhone(
        string? fieldType,
        string? autocomplete,
        string? fieldName,
        string? htmlId,
        string? placeholder,
        string? label)
    {
        // Arrange
        var field = CreateField(
            fieldType,
            autocomplete,
            fieldName,
            htmlId,
            placeholder,
            label);

        // Act
        var result = _classifier.Classify(field);

        // Assert
        Assert.Equal(FormFieldCategory.Phone, result);
    }

    // --------------------------------------------------
    // ADDRESS
    // --------------------------------------------------

    [Theory]
    [InlineData("text", "street-address", null, null, null, null)]
    [InlineData("text", null, "address", null, null, null)]
    [InlineData("text", null, null, "postal-code", null, null)]
    [InlineData("text", null, null, null, null, "Postnummer")]
    [InlineData("text", null, null, null, "Ange din adress", null)]
    public void Classify_WhenAddressField_ReturnsAddress(
        string? fieldType,
        string? autocomplete,
        string? fieldName,
        string? htmlId,
        string? placeholder,
        string? label)
    {
        // Arrange
        var field = CreateField(
            fieldType,
            autocomplete,
            fieldName,
            htmlId,
            placeholder,
            label);

        // Act
        var result = _classifier.Classify(field);

        // Assert
        Assert.Equal(FormFieldCategory.Address, result);
    }

    // --------------------------------------------------
    // NAME
    // --------------------------------------------------

    [Theory]
    [InlineData("text", "given-name", null, null, null, null)]
    [InlineData("text", null, "firstname", null, null, null)]
    [InlineData("text", null, null, "fullname", null, null)]
    [InlineData("text", null, null, null, null, "Förnamn")]
    [InlineData("text", null, null, null, "Ange ditt namn", null)]
    public void Classify_WhenNameField_ReturnsName(
        string? fieldType,
        string? autocomplete,
        string? fieldName,
        string? htmlId,
        string? placeholder,
        string? label)
    {
        // Arrange
        var field = CreateField(
            fieldType,
            autocomplete,
            fieldName,
            htmlId,
            placeholder,
            label);

        // Act
        var result = _classifier.Classify(field);

        // Assert
        Assert.Equal(FormFieldCategory.Name, result);
    }

    // --------------------------------------------------
    // FREE TEXT
    // --------------------------------------------------

    [Fact]
    public void Classify_WhenFieldIsTextArea_ReturnsFreeText()
    {
        // Arrange
        var field = CreateField(fieldType: "textarea");

        // Act
        var result = _classifier.Classify(field);

        // Assert
        Assert.Equal(FormFieldCategory.FreeText, result);
    }

    // --------------------------------------------------
    // UNKNOWN
    // --------------------------------------------------

    [Theory]
    [InlineData("text")]
    [InlineData("checkbox")]
    [InlineData("radio")]
    [InlineData("password")]
    [InlineData("number")]
    public void Classify_WhenFieldCannotBeCategorized_ReturnsUnknown(
        string fieldType)
    {
        // Arrange
        var field = CreateField(fieldType: fieldType);

        // Act
        var result = _classifier.Classify(field);

        // Assert
        Assert.Equal(FormFieldCategory.Unknown, result);
    }

    // --------------------------------------------------
    // NORMALIZATION
    // --------------------------------------------------

    [Theory]
    [InlineData(" EMAIL ")]
    [InlineData("Email")]
    [InlineData("eMaIl")]
    public void Classify_WhenEmailTypeHasDifferentCasingOrWhitespace_ReturnsEmail(
        string fieldType)
    {
        // Arrange
        var field = CreateField(fieldType: fieldType);

        // Act
        var result = _classifier.Classify(field);

        // Assert
        Assert.Equal(FormFieldCategory.Email, result);
    }

    // --------------------------------------------------
    // NULL ARGUMENT
    // --------------------------------------------------

    [Fact]
    public void Classify_WhenFieldIsNull_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => _classifier.Classify(null!));
    }

    // --------------------------------------------------
    // TEST HELPER
    // --------------------------------------------------

    private static FormFieldObservation CreateField(
        string? fieldType = null,
        string? autocomplete = null,
        string? fieldName = null,
        string? htmlId = null,
        string? placeholder = null,
        string? label = null)
    {
        return new FormFieldObservation
        {
            FieldType = fieldType,
            Autocomplete = autocomplete,
            FieldName = fieldName,
            HtmlId = htmlId,
            Placeholder = placeholder,
            Label = label
        };
    }
}
