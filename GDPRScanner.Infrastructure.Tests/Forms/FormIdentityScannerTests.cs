using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Scanning.Forms;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Tests.TestSupport;
using GDPRScanner.Shared.Enums;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Forms;

[Trait("Category", "BrowserIntegration")]
public sealed class FormIdentityScannerTests(FormPrivacyBrowser fixture) : IClassFixture<FormPrivacyBrowser>
{
    [Theory]
    [InlineData("<form aria-label='Skriv till oss'><input></form>", "Skriv till oss", "AriaLabel", "Contact", "Name")]
    [InlineData("<h2 id='title'>Customer support</h2><form aria-labelledby='title' aria-label='Other name'><h3>Other title</h3><input></form>", "Customer support", "AriaLabelledBy", null, null)]
    [InlineData("<form><h2>Kontakta oss</h2><input></form>", "Kontakta oss", "FormHeading", "Contact", "Name")]
    [InlineData("<section><h2>Nyhetsbrev</h2><div><form><input type='email'></form></div></section>", "Nyhetsbrev", "NearbyHeading", "Newsletter", "Name")]
    [InlineData("<h1>Contact us</h1><form><input></form>", null, null, null, null)]
    [InlineData("<form><h2 hidden>Newsletter</h2><input><button>Send message</button></form>", null, null, "Contact", "Button")]
    [InlineData("<form><input type='email'><input type='submit' value='Subscribe'></form>", null, null, "Newsletter", "Button")]
    [InlineData("<form><input><button>Boka</button></form>", null, null, "Booking", "Button")]
    [InlineData("<form><input type='search'></form>", null, null, "Search", "FieldPattern")]
    [InlineData("<form><input type='email'><textarea name='message'></textarea></form>", null, null, "Contact", "FieldPattern")]
    [InlineData("<form><input type='email'><button>Submit</button></form>", null, null, null, null)]
    [InlineData("<a href='#subscription'>Prenumerera</a><form id='subscription'><input type='email'></form>", null, null, "Newsletter", "FormLink")]
    [InlineData("<a href='#other'>Subscribe</a><div id='other'></div><form><input></form>", null, null, null, null)]
    [InlineData("<form><button>Contact us</button><button>Subscribe</button></form>", null, null, null, "ConflictingEvidence")]
    [InlineData("<form><input><script>const title = 'Subscribe';</script><button hidden>Subscribe</button></form>", null, null, null, null)]
    public async Task UsesLocalEvidenceAndPreservesObservedNames(
        string html, string? name, string? nameSource, string? purpose, string? purposeSource)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync(html);
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier())
            .ScanPageAsync(Guid.NewGuid(), page, "https://example.com/");
        var identity = forms.First(form => !form.IsStandalone).Identification;

        Assert.Equal(name, identity?.Name);
        Assert.Equal(nameSource, identity?.NameSource);
        Assert.Equal(purpose, identity?.Purpose);
        Assert.Equal(purposeSource, identity?.PurposeSource);
        if (purpose is not null) Assert.False(string.IsNullOrWhiteSpace(identity?.Evidence));
    }

    [Theory]
    [InlineData("https://example.com/contact", "Contact")]
    [InlineData("https://example.com/nyhetsbrev", "Newsletter")]
    [InlineData("https://example.com/book-appointment", "Booking")]
    [InlineData("https://contact.example.com/?newsletter=true", null)]
    public async Task PageUrlIsOnlyAWeakFallbackForASingleForm(string url, string? purpose)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("<form><input></form>");
        var form = Assert.Single(await new PlaywrightFormScanner(new FormFieldClassifier())
            .ScanPageAsync(Guid.NewGuid(), page, url));
        Assert.Null(form.Identification?.Name);
        Assert.Equal(purpose, form.Identification?.Purpose);
        Assert.Equal(purpose is null ? null : "PageUrl", form.Identification?.PurposeSource);
    }

    [Fact]
    public async Task ContactPageDoesNotGiveTheSamePurposeToSearchAndNewsletterForms()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <header><form><input type="search"></form></header>
            <section><h2>Kontakta oss</h2><form><input type="email" required><textarea name="message"></textarea></form></section>
            <footer><form><input type="email"><button>Subscribe</button></form></footer>
            """);
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier())
            .ScanPageAsync(Guid.NewGuid(), page, "https://example.com/contact");

        Assert.Equal(["Search", "Contact", "Newsletter"], forms.Select(form => form.Identification?.Purpose));
        Assert.Equal(["FieldPattern", "Name", "Button"], forms.Select(form => form.Identification?.PurposeSource));
        Assert.True(forms[1].FieldObservations[0].IsRequired);
        Assert.Equal(GDPRScanner.Domain.Enums.Forms.FormFieldCategory.Email, forms[1].FieldObservations[0].Category);
    }

    [Fact]
    public async Task SharedHeadingAndLinksToAnotherFormDoNotBecomeThisFormsName()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <section><h2>Newsletter</h2>
              <form><input></form><form id="signup"><input></form>
            </section><a href="#signup">Subscribe</a>
            """);
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier())
            .ScanPageAsync(Guid.NewGuid(), page, "https://example.com/contact");
        Assert.Null(forms[0].Identification);
        Assert.Null(forms[1].Identification?.Name);
        Assert.Equal("Newsletter", forms[1].Identification?.Purpose);
        Assert.Equal("FormLink", forms[1].Identification?.PurposeSource);
    }

    [Theory]
    [InlineData("<form><input type='email'></form>", "Contact us", "Contact", "NavigationLink")]
    [InlineData("<form><input type='email'></form>", "Subscribe", "Newsletter", "NavigationLink")]
    [InlineData("<form><input type='search'></form>", "Contact us", "Search", "FieldPattern")]
    [InlineData("<form><input></form><form><input></form>", "Contact us", null, null)]
    [InlineData("<form><input></form>", "Contact us</a><a href='/generic'>Subscribe", null, "ConflictingEvidence")]
    public async Task UsesActualIncomingLinkTextWithoutOverridingStrongerFormEvidence(
        string html, string linkText, string? purpose, string? purposeSource)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = "<a href='/generic'>" + linkText + "</a><a href='#privacy'>Privacy Policy</a>";
        server.HtmlPages["/generic"] = html;
        var detector = new Mock<IConsentPageScanner>();
        detector.Setup(value => value.ScanPageAsync(It.IsAny<Guid>(), It.IsAny<IPage>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, IPage _, CancellationToken _) => Task.FromResult(new ConsentScanResult
            {
                Observation = new ConsentObservation { ScanId = id, DetectionStatus = ConsentDetectionStatus.NotDetected }
            }));
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync,
            consentScanner: detector.Object, playwrightFormScanner: new PlaywrightFormScanner(new FormFieldClassifier()));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));

        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/", deadline.Token);

        Assert.Equal(FormScanStatus.Completed, result.FormStatus);
        Assert.NotEmpty(result.FormObservations);
        Assert.All(result.FormObservations, form =>
        {
            Assert.Equal(purpose, form.Identification?.Purpose);
            Assert.Equal(purposeSource, form.Identification?.PurposeSource);
        });
    }
}
