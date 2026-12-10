using GDPRScanner.Application.Rules.Forms;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Infrastructure.Scanning.Forms;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Tests.Forms;

[Trait("Category", "BrowserIntegration")]
public sealed class PlaywrightFormPrivacyTests(FormPrivacyBrowser fixture) : IClassFixture<FormPrivacyBrowser>
{
    [Theory]
    [InlineData("<form><input><a href='/privacy'>Privacy Policy</a></form>", true, false, false)]
    [InlineData("<form><input><p>Vi behandlar dina personuppgifter för att besvara din fråga.</p></form>", false, true, false)]
    [InlineData("<form aria-describedby='notice'><input></form><p id='notice'>We use your personal data to reply.</p>", false, true, false)]
    [InlineData("<form><input aria-describedby='notice'></form><p id='notice'><a href='/privacy'>Integritetspolicy</a></p>", true, false, false)]
    [InlineData("<form><input></form><p><a href='/privacy'>Privacy policy</a></p>", false, false, true)]
    [InlineData("<form><input></form><footer><a href='/privacy'>Privacy policy</a></footer>", false, false, true)]
    [InlineData("<form><input></form>", false, false, false)]
    [InlineData("<form><input><a href='/privacy' hidden>Privacy Policy</a><p style='display:none'>Your personal data</p></form>", false, false, false)]
    [InlineData("<form><input><a style='opacity:0' href='/privacy'>Privacy Policy</a></form>", false, false, false)]
    [InlineData("<form><input><script>const text = 'Your personal data';</script></form>", false, false, false)]
    [InlineData("<form><input><a href='javascript:void(0)'>Privacy Policy</a></form>", false, false, false)]
    [InlineData("<form><input></form><form><input><a href='/privacy'>Privacy Policy</a></form>", false, false, false)]
    public async Task PrivacyEvidence_ActivatesExistingRulesWithoutAssumingPageWideAssociation(
        string html, bool linkFound, bool textFound, bool unclear)
    {
        await using var browserContext = await fixture.Browser.NewContextAsync();
        var page = await browserContext.NewPageAsync();
        await page.SetContentAsync("<base href='https://example.com/contact'>" + html);
        var scanner = new PlaywrightFormScanner(new FormFieldClassifier());

        var forms = await scanner.ScanPageAsync(Guid.NewGuid(), page, "https://example.com/contact");
        var form = forms.First();

        Assert.True(form.PrivacyInformationCheckCompleted);
        Assert.Equal(linkFound, form.PrivacyLinkFound);
        Assert.Equal(textFound, form.PrivacyTextFound);
        Assert.Equal(unclear, form.AssociationIsUnclear);
        if (linkFound)
            Assert.Equal("https://example.com/privacy", form.PrivacyInformation?.PolicyUrl);
        if (linkFound || textFound || unclear)
            Assert.False(string.IsNullOrWhiteSpace(form.PrivacyInformationExcerpt));

        var analysis = new ScanAnalysisContext();
        analysis.AddFormObservations([form]);
        var missing = new FormWithoutPrivacyInformationRule().Evaluate(analysis);
        var ambiguous = new UnclearPrivacyInformationRule().Evaluate(analysis);
        Assert.Equal(!linkFound && !textFound && !unclear, missing.Count == 1);
        Assert.Equal(unclear, ambiguous.Count == 1);
        Assert.All(missing.Concat(ambiguous), finding =>
            Assert.Contains(form.FormId, finding.SupportingObservationIds));
    }

    // Tests that required fields are preserved and standalone fields are not incorrectly marked as privacy-checked
    [Fact]
    public async Task RequiredFieldsArePreserved_AndStandaloneFieldsAreNotClaimedAsPrivacyChecked()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <form><input name="email" type="email" required><input name="phone" type="tel"></form>
            <input name="contactEmail" type="email">
            """);
        var scanner = new PlaywrightFormScanner(new FormFieldClassifier());

        var forms = await scanner.ScanPageAsync(Guid.NewGuid(), page, "https://example.com/contact");

        var form = Assert.Single(forms, item => !item.IsStandalone);
        Assert.True(form.FieldObservations.Single(field => field.FieldName == "email").IsRequired);
        Assert.False(form.FieldObservations.Single(field => field.FieldName == "phone").IsRequired);
        
        var standalone = Assert.Single(forms, item => item.IsStandalone);
        Assert.False(standalone.PrivacyInformationCheckCompleted);
        
        var analysis = new ScanAnalysisContext();
        analysis.AddFormObservations([standalone]);
        Assert.Empty(new FormWithoutPrivacyInformationRule().Evaluate(analysis));
    }

    // Tests that standalone cookie consent checkboxes are filtered out and not included in the form observations
    [Fact]
    public async Task StandaloneCookieConsentCheckboxes_AreFilteredOut()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
        <div id="cookie-banner">
            <label>
                <input type="checkbox" id="cookie-consent-marketing" name="cookie-consent-marketing" />
                Marketing cookies
            </label>
            <label>
                <input type="checkbox" id="cookie-consent-analytics" name="cookie-consent-analytics" />
                Analytics cookies
            </label>
        </div>
        """);

        var scanner = new PlaywrightFormScanner(new FormFieldClassifier());
        var forms = await scanner.ScanPageAsync(Guid.NewGuid(), page, "https://example.com");

        Assert.DoesNotContain(forms, item => item.IsStandalone);
    }

    // Tests that standalone personal data fields are preserved and not filtered out
    [Fact]
    public async Task StandalonePersonalDataField_IsKept()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
        <label for="contact-email">Email</label>
        <input id="contact-email" name="contactEmail" type="email" />
        """);

        var scanner = new PlaywrightFormScanner(new FormFieldClassifier());
        var forms = await scanner.ScanPageAsync(Guid.NewGuid(), page, "https://example.com");

        var standalone = Assert.Single(forms, item => item.IsStandalone);
        var field = Assert.Single(standalone.FieldObservations);

        Assert.Equal("Email", field.Category.ToString());
        Assert.False(standalone.PrivacyInformationCheckCompleted);
    }

    [Fact]
    public async Task CancellationDoesNotProduceACompletedPrivacyCheck()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("<form><input></form>");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(
                Guid.NewGuid(), page, "https://example.com", cancellation.Token));
    }
}

public sealed class FormPrivacyBrowser : IAsyncLifetime
{
    private IPlaywright? _playwright;
    public IBrowser Browser { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new() { Headless = true });
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null) await Browser.DisposeAsync();
        _playwright?.Dispose();
    }
}
