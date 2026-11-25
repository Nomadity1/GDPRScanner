
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Enums.Forms;
using GDPRScanner.Infrastructure.Scanning.Forms;

namespace GDPRScanner.Infrastructure.Tests.Forms;

// Class to test that FormScanner finds and describes forms and form fields correctly, including their attributes and classification
public class LegacyHtmlFormScannerTests
{
    private readonly LegacyHtmlFormScanner _legacyHtmlscanner =
        new(new FormFieldClassifier());

    private const string PageUrl = "https://example.com/contact";

    // --------------------------------------------------
    // FORM DETECTION
    // --------------------------------------------------

    [Fact]
    public async Task CreateFormObservation_WhenHtmlContainsForm_ReturnsOneObservation()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <html>
                <body>
                    <form>
                        <input type="text" name="firstname" />
                    </form>
                </body>
            </html>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);

        Assert.Equal(scanId, observation.ScanId);
        Assert.Equal(PageUrl, observation.SourcePageUrl);
    }

    [Fact]
    public async Task CreateFormObservation_WhenHtmlContainsNoForms_ReturnsEmptyList()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <html>
                <body>
                    <input type="text" name="firstname" />
                    <p>No form here.</p>
                </body>
            </html>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task CreateFormObservation_WhenHtmlContainsMultipleForms_ReturnsAllForms()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <html>
                <body>
                    <form id="contact-form">
                        <input type="email" name="email" />
                    </form>

                    <form id="login-form">
                        <input type="password" name="password" />
                    </form>
                </body>
            </html>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        Assert.Equal(2, result.Count);
    }

    // --------------------------------------------------
    // FORM ACTION AND METHOD
    // --------------------------------------------------

    [Fact]
    public async Task CreateFormObservation_WhenActionIsRelative_ResolvesAbsoluteUrl()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form action="/submit" method="post">
                <input type="text" name="message" />
            </form>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);

        Assert.Equal(
            "https://example.com/submit",
            observation.Action);

        Assert.Equal("POST", observation.Method);
    }

    [Fact]
    public async Task CreateFormObservation_WhenActionIsMissing_UsesPageUrl()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form>
                <input type="text" name="message" />
            </form>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);

        Assert.Equal(PageUrl, observation.Action);
    }

    [Fact]
    public async Task CreateFormObservation_WhenMethodIsMissing_UsesGet()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form>
                <input type="text" name="message" />
            </form>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);

        Assert.Equal("GET", observation.Method);
    }

    // --------------------------------------------------
    // FORM FIELD DETECTION
    // --------------------------------------------------

    [Fact]
    public async Task CreateFormObservation_WhenFormContainsDifferentFields_IdentifiesAllFields()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form>
                <input type="text" name="firstname" />
                <input type="email" name="email" />
                <input type="tel" name="phone" />
                <textarea name="message"></textarea>
                <select name="country">
                    <option value="SE">Sweden</option>
                </select>
            </form>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);

        Assert.Equal(5, observation.FieldObservations.Count);
    }

    // --------------------------------------------------
    // FIELD ATTRIBUTES
    // --------------------------------------------------

    [Fact]
    public async Task CreateFormObservation_WhenFieldHasAttributes_StoresThemCorrectly()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form>
                <label for="email-field">E-postadress</label>
                <input
                    id="email-field"
                    type="email"
                    name="email"
                    autocomplete="email"
                    placeholder="Ange din e-post"
                    required />
            </form>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);
        var field = Assert.Single(observation.FieldObservations);

        Assert.Equal(scanId, field.ScanId);
        Assert.Equal("email-field", field.HtmlId);
        Assert.Equal("email", field.FieldName);
        Assert.Equal("email", field.FieldType);
        Assert.Equal("email", field.Autocomplete);
        Assert.Equal("Ange din e-post", field.Placeholder);
        Assert.Equal("E-postadress", field.Label);
        Assert.True(field.IsRequired);
    }

    // --------------------------------------------------
    // FIELD IDENTITY
    // --------------------------------------------------

    [Fact]
    public async Task CreateFormObservation_WhenFieldHasHtmlId_UsesSeparateInternalGuid()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form>
                <input id="email-field" type="email" name="email" />
            </form>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);
        var field = Assert.Single(observation.FieldObservations);

        Assert.Equal("email-field", field.HtmlId);
        Assert.NotEqual(Guid.Empty, field.FormFieldId);
    }

    [Fact]
    public async Task CreateFormObservation_WhenFieldsHaveNoHtmlId_GeneratesUniqueInternalGuids()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form>
                <input type="text" name="firstname" />
                <input type="email" name="email" />
            </form>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);

        var fields = observation.FieldObservations;

        Assert.Equal(2, fields.Count);
        Assert.All(fields, field =>
            Assert.NotEqual(Guid.Empty, field.FormFieldId));

        Assert.NotEqual(
            fields[0].FormFieldId,
            fields[1].FormFieldId);
    }

    // --------------------------------------------------
    // LABEL DETECTION
    // --------------------------------------------------

    [Fact]
    public async Task CreateFormObservation_WhenLabelIsAssociatedByForAttribute_FindsLabel()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form>
                <label for="name-field">Ditt namn</label>
                <input id="name-field" type="text" name="name" />
            </form>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);
        var field = Assert.Single(observation.FieldObservations);

        Assert.Equal("Ditt namn", field.Label);
        Assert.Equal(FormFieldCategory.Name, field.Category);
    }

    [Fact]
    public async Task CreateFormObservation_WhenFieldIsInsideLabel_FindsParentLabel()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form>
                <label>
                    E-postadress
                    <input type="email" name="email" />
                </label>
            </form>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);
        var field = Assert.Single(observation.FieldObservations);

        Assert.Equal("E-postadress", field.Label);
        Assert.Equal(FormFieldCategory.Email, field.Category);
    }

    // --------------------------------------------------
    // FIELD CLASSIFICATION
    // --------------------------------------------------

    [Fact]
    public async Task CreateFormObservation_WhenFieldsAreClassified_StoresCorrectCategories()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form>
                <input type="text" name="firstname" />
                <input type="email" name="email" />
                <input type="tel" name="phone" />
                <input type="text" name="address" />
                <textarea name="message"></textarea>
                <input type="checkbox" name="newsletter" />
            </form>
            """;

        // Act
        var result = await _legacyHtmlscanner.CreateFormObservationAsync(
            scanId, PageUrl, html);

        // Assert
        var observation = Assert.Single(result);

        Assert.Collection(
            observation.FieldObservations,
            field => Assert.Equal(FormFieldCategory.Name, field.Category),
            field => Assert.Equal(FormFieldCategory.Email, field.Category),
            field => Assert.Equal(FormFieldCategory.Phone, field.Category),
            field => Assert.Equal(FormFieldCategory.Address, field.Category),
            field => Assert.Equal(FormFieldCategory.FreeText, field.Category),
            field => Assert.Equal(FormFieldCategory.Unknown, field.Category));
    }

    // --------------------------------------------------
    // CANCELLATION
    // --------------------------------------------------

    [Fact]
    public async Task CreateFormObservation_WhenCancellationIsRequested_ThrowsOperationCanceledException()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        const string html = """
            <form>
                <input type="email" name="email" />
            </form>
            """;

        using var cancellationTokenSource =
            new CancellationTokenSource();

        cancellationTokenSource.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _legacyHtmlscanner.CreateFormObservationAsync(
                scanId,
                PageUrl,
                html,
                cancellationTokenSource.Token));
    }
}
