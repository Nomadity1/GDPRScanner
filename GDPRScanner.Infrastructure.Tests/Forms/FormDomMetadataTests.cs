using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Infrastructure.Scanning.Forms;

namespace GDPRScanner.Infrastructure.Tests.Forms;

[Trait("Category", "BrowserIntegration")]
public sealed class FormDomMetadataTests(FormPrivacyBrowser fixture) : IClassFixture<FormPrivacyBrowser>
{
    [Fact]
    public async Task GuideForm_ReadsAriaAndConfigurationRequirements_NameAndProcessingText()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <section><div class="layout">
              <div><h3>Gratis GDPR-Guide!</h3><p>Fyll i din mejladress för att få guiden.</p></div>
              <div><div data-sqsp-block="form">
                <script type="application/json">{"formName":"GDPR-Guide","formFields":[
                  {"id":"email-a","type":"email","required":true},
                  {"id":"consent-a","type":"checkbox","required":true}
                ]}</script>
                <div><div><div><form novalidate>
                  <div id="email-a"><label for="email-a-field">Email</label><input id="email-a-field" type="email" aria-required="true"></div>
                  <fieldset id="consent-a"><legend>Samtycke</legend>
                    <p>När du anger dina uppgifter kommer vi att använda dessa uppgifter för kommunikation om våra tjänster.</p>
                    <label><input type="checkbox" name="consent-a-field">Jag samtycker</label>
                  </fieldset>
                  <div aria-hidden="true" style="position:absolute;left:-5000px"><input name="extra" type="text" aria-required="false"></div>
                  <button>GDPR-Guiden</button>
                </form></div></div></div>
              </div></div>
            </div></section>
            """);
        var form = Assert.Single(await new PlaywrightFormScanner(new FormFieldClassifier())
            .ScanPageAsync(Guid.NewGuid(), page, "https://example.com/"));
        Assert.Equal("Gratis GDPR-Guide!", form.Identification?.Name);
        Assert.Equal("NearbyHeading", form.Identification?.NameSource);
        var email = form.FieldObservations[0];
        Assert.True(email.IsRequired);
        Assert.Equal("AriaRequired", email.RequiredSource);
        Assert.True(email.IsVisible);
        var consent = form.FieldObservations[1];
        Assert.True(consent.IsRequired);
        Assert.Equal("FormConfiguration", consent.RequiredSource);
        Assert.Null(consent.RequiredScope);
        Assert.Equal("Jag samtycker", consent.Label);
        var extra = form.FieldObservations[2];
        Assert.False(extra.IsVisible);
        Assert.False(extra.IsRequired);
        Assert.True(form.PrivacyTextFound);
        Assert.False(form.AssociationIsUnclear);
        Assert.Contains("använda dessa uppgifter", form.PrivacyInformationExcerpt);
    }

    [Fact]
    public async Task DuplicateFieldIdsAndConfigurationsStayWithinTheirOwnFormBlock()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <div data-sqsp-block="form">
              <script type="application/json">{"formName":"Guide","formFields":[{"id":"shared","type":"email","required":true}]}</script>
              <form><div id="shared"><label for="shared-field">Guide email</label><input id="shared-field" type="email"></div></form>
            </div>
            <div data-sqsp-block="form">
              <script type="application/json">{"formName":"Checklista","formFields":[{"id":"shared","type":"email","required":false}]}</script>
              <form><div id="shared"><label for="shared-field">Checklist email</label><input id="shared-field" type="email"></div></form>
            </div>
            """);
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier())
            .ScanPageAsync(Guid.NewGuid(), page, "https://example.com/");
        Assert.Equal("Guide", forms[0].Identification?.Name);
        Assert.Equal("FormConfiguration", forms[0].Identification?.NameSource);
        Assert.Equal("Checklista", forms[1].Identification?.Name);
        Assert.Equal("Guide email", forms[0].FieldObservations[0].Label);
        Assert.Equal("Checklist email", forms[1].FieldObservations[0].Label);
        Assert.True(forms[0].FieldObservations[0].IsRequired);
        Assert.False(forms[1].FieldObservations[0].IsRequired);
    }

    [Fact]
    public async Task PreservesExplicitLabelsOutsideAFormWhenTheControlIdIsUnique()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("<label for='address'>Your email</label><form><input id='address' type='text'></form>");
        var form = Assert.Single(await new PlaywrightFormScanner(new FormFieldClassifier())
            .ScanPageAsync(Guid.NewGuid(), page, "https://example.com/"));
        Assert.Equal("Your email", form.FieldObservations[0].Label);
        Assert.Equal(GDPRScanner.Domain.Enums.Forms.FormFieldCategory.Email, form.FieldObservations[0].Category);
    }

    [Fact]
    public async Task RequiredCheckboxGroupIsNotPresentedAsEachChoiceBeingMandatory()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <div data-sqsp-block="form">
              <script type="application/json">{"formName":"Preferences","formFields":[{"id":"choices","type":"checkbox","required":true}]}</script>
              <form><fieldset id="choices">
                <label><input type="checkbox" name="choices-field">Email</label>
                <label><input type="checkbox" name="choices-field">Phone</label>
              </fieldset></form>
            </div>
            """);
        var form = Assert.Single(await new PlaywrightFormScanner(new FormFieldClassifier())
            .ScanPageAsync(Guid.NewGuid(), page, "https://example.com/"));
        Assert.All(form.FieldObservations, field =>
        {
            Assert.True(field.IsRequired);
            Assert.Equal("Group", field.RequiredScope);
            Assert.Equal("FormConfiguration", field.RequiredSource);
        });
    }

    [Theory]
    [InlineData("<form><input required><input></form>", true, "HtmlRequired")]
    [InlineData("<form><input aria-required='true'><input></form>", true, "AriaRequired")]
    [InlineData("<form><input aria-required='false'><input></form>", false, null)]
    [InlineData("<form><fieldset aria-required='true'><input type='checkbox'></fieldset><input></form>", true, "GroupAriaRequired")]
    [InlineData("<div data-sqsp-block='form'><script type='application/json'>{invalid</script><form><input><input></form></div>", false, null)]
    [InlineData("<script type='application/json'>{\"formName\":\"Other\",\"formFields\":[{\"id\":\"field\",\"required\":true}]}</script><form><input id='field'><input></form>", false, null)]
    public async Task ReadsDeclaredRequirementsWithoutBorrowingUnrelatedOrInvalidConfiguration(
        string html, bool required, string? source)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync(html);
        var form = Assert.Single(await new PlaywrightFormScanner(new FormFieldClassifier())
            .ScanPageAsync(Guid.NewGuid(), page, "https://example.com/"));
        Assert.Equal(required, form.FieldObservations[0].IsRequired);
        Assert.Equal(source, form.FieldObservations[0].RequiredSource);
        Assert.False(form.FieldObservations[1].IsRequired);
    }

    [Theory]
    [InlineData("Your details will be used to send you updates.", true)]
    [InlineData("We <strong>use</strong> your details to send updates.", true)]
    [InlineData("Vi använder dina uppgifter för att skicka information om våra tjänster.", true)]
    [InlineData("Jag samtycker", false)]
    [InlineData("Fyll i formuläret för att få guiden.", false)]
    public async Task ProcessingTextIsSeparateFromAGenericConsentLabel(string text, bool found)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("<form><input><p>" + text + "</p></form>");
        var form = Assert.Single(await new PlaywrightFormScanner(new FormFieldClassifier())
            .ScanPageAsync(Guid.NewGuid(), page, "https://example.com/"));
        Assert.Equal(found, form.PrivacyTextFound);
    }
}
