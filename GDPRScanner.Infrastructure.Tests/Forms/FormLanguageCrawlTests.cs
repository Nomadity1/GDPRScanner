using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Abstractions.Forms;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Scanning.Forms;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Tests.TestSupport;
using GDPRScanner.Shared.Enums;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Forms;

[Trait("Category", "BrowserIntegration")]
public sealed class FormLanguageCrawlTests
{
    private const string Technical = "<input type='hidden' name='technical'>";
    private const string Form = "<form><input type='email'></form>";

    [Fact]
    public async Task SwedishFormsPreventEnglishPagesFromBeingVisited()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = Page("sv-SE", Form + "<a href='/en/home'>English</a><a href='/kontakt'>Kontakt</a>");
        server.HtmlPages["/kontakt"] = Page("sv", Form);
        server.HtmlPages["/en/home"] = Page("en", Form);
        var recording = new RecordingForms();

        var result = await Scan(server, recording);

        Assert.Equal(FormScanStatus.Completed, result.FormStatus);
        Assert.Equal(2, result.FormObservations.Count(form => !form.IsStandalone));
        Assert.All(result.FormObservations, form => { Assert.Equal("sv", form.PageLanguage); Assert.Null(form.LanguageFallbackFrom); });
        Assert.DoesNotContain("/en/home", server.ReceivedPaths);
    }

    [Fact]
    public async Task SwedishContactPageIsSearchedBeforeEarlierEnglishLinks()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = Page("sv", Technical + "<a href='/en/home'>English</a><a href='/sv/kontakt'>Kontakt</a>");
        server.HtmlPages["/sv/kontakt"] = Page("sv", Form);
        server.HtmlPages["/en/home"] = Page("en", Form);
        var recording = new RecordingForms();

        var result = await Scan(server, recording);

        Assert.Single(result.FormObservations, form => !form.IsStandalone);
        Assert.Contains(server.Origin + "/sv/kontakt", recording.Pages);
        Assert.DoesNotContain("/en/home", server.ReceivedPaths);
        Assert.All(result.FormObservations, form => Assert.Equal("sv", form.PageLanguage));
    }

    [Fact]
    public async Task StandaloneFieldsDoNotBlockEnglishFallbackAfterTheSwedishSearch()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = Page("sv", Technical + "<a href='/en/home'>English</a><a href='/sv/info'>Information</a>");
        server.HtmlPages["/sv/info"] = Page("sv", Technical);
        server.HtmlPages["/en/home"] = Page("en", Form);
        var recording = new RecordingForms();

        var result = await Scan(server, recording);

        Assert.Equal(FormScanStatus.Completed, result.FormStatus);
        var form = Assert.Single(result.FormObservations);
        Assert.False(form.IsStandalone);
        Assert.Equal("en", form.PageLanguage);
        Assert.Equal("sv", form.LanguageFallbackFrom);
        Assert.True(recording.Pages.IndexOf(server.Origin + "/sv/info") < recording.Pages.IndexOf(server.Origin + "/en/home"));
    }

    [Theory]
    [InlineData("<link rel='alternate' hreflang='en-GB' href='/translated'>")]
    [InlineData("<a hreflang='en' href='/translated'>English</a>")]
    public async Task HreflangAlternativesCanSupplyTheFallbackWithoutALanguagePath(string link)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = Page("sv", Technical + link);
        server.HtmlPages["/translated"] = Page("en-GB", Form);
        var result = await Scan(server, new RecordingForms());
        var form = Assert.Single(result.FormObservations);
        Assert.Equal("en", form.PageLanguage);
        Assert.Equal("sv", form.LanguageFallbackFrom);
    }

    [Fact]
    public async Task AnUnmarkedEnglishRootDoesNotHideAnAvailableSwedishVersion()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = Page("en", Form + "<a href='/sv/home' hreflang='sv'>Svenska</a>");
        server.HtmlPages["/sv/home"] = Page("sv", Form);
        var result = await Scan(server, new RecordingForms());
        var form = Assert.Single(result.FormObservations);
        Assert.Equal(server.Origin + "/sv/home", form.SourcePageUrl);
        Assert.Equal("sv", form.PageLanguage);
        Assert.Null(form.LanguageFallbackFrom);
    }

    [Fact]
    public async Task AnExplicitEnglishStartAddressKeepsEnglishAsThePreference()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/en/home"] = Page("en", Form + "<a href='/sv/home'>Svenska</a>");
        server.HtmlPages["/sv/home"] = Page("sv", Form);
        var result = await Scan(server, new RecordingForms(), "/en/home");
        var form = Assert.Single(result.FormObservations);
        Assert.Equal("en", form.PageLanguage);
        Assert.Null(form.LanguageFallbackFrom);
        Assert.DoesNotContain("/sv/home", server.ReceivedPaths);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RedirectsAndDocumentLanguageDoNotMixEnglishFormsIntoSwedishResults(bool redirect)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = Page("sv", Technical + "<a href='/unmarked'>Other</a><a href='/sv/contact'>Kontakt</a>");
        if (redirect) server.RedirectPages["/unmarked"] = server.Origin + "/en/final";
        else server.HtmlPages["/unmarked"] = Page("en", Form);
        server.HtmlPages["/en/final"] = Page("en", Form);
        server.HtmlPages["/sv/contact"] = Page("sv", Form);
        var result = await Scan(server, new RecordingForms());
        Assert.Single(result.FormObservations, form => !form.IsStandalone);
        Assert.All(result.FormObservations, form =>
        {
            Assert.Equal("sv", form.PageLanguage);
            Assert.DoesNotContain("/en/", form.SourcePageUrl);
            Assert.Null(form.LanguageFallbackFrom);
        });
    }

    [Fact]
    public async Task ReservesABoundedFallbackWithoutExceedingTheExistingTenPageLimit()
    {
        await using var server = new PolicyTestServer();
        var links = "<a href='/en/home'>English</a>";
        for (var index = 0; index < 40; index++)
        {
            links += $"<a href='/sv/info-{index}'>Information {index}</a>";
            server.HtmlPages[$"/sv/info-{index}"] = Page("sv", Technical);
        }
        server.HtmlPages["/"] = Page("sv", Technical + links);
        server.HtmlPages["/en/home"] = Page("en", Form);
        var recording = new RecordingForms();

        var result = await Scan(server, recording);

        Assert.Equal(FormScanStatus.Completed, result.FormStatus);
        Assert.Equal(10, recording.Pages.Count);
        Assert.EndsWith("/en/home", recording.Pages.Last());
        Assert.Equal("sv", Assert.Single(result.FormObservations).LanguageFallbackFrom);
    }

    [Fact]
    public async Task WaitsForConfiguredSwedishFormsBeforeConsideringEnglishFallback()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = Page("sv", Technical + """
            <div data-sqsp-block="form">
              <script type="application/json">{"formName":"Guide","formFields":[{"id":"email","required":true}]}</script>
              <div id="mount"></div>
            </div>
            <a href="/en/home">English</a>
            <script>setTimeout(() => document.getElementById('mount').innerHTML =
                '<form><input id="email-field" type="email"></form>', 350);</script>
            """);
        server.HtmlPages["/en/home"] = Page("en", Form);
        var result = await Scan(server, new RecordingForms());
        Assert.Equal(FormScanStatus.Completed, result.FormStatus);
        var form = Assert.Single(result.FormObservations, value => !value.IsStandalone);
        Assert.Equal("sv", form.PageLanguage);
        Assert.Equal("Guide", form.Identification?.Name);
        Assert.True(form.FieldObservations[0].IsRequired);
        Assert.DoesNotContain("/en/home", server.ReceivedPaths);
    }

    private static string Page(string language, string body) =>
        $"<html lang='{language}'><body><a href='#privacy'>Privacy Policy</a>{body}</body></html>";

    [Fact]
    public async Task SwedishBookingLinksAreMergedAcrossPagesAndDoNotBecomeEnglishForms()
    {
        await using var server = new PolicyTestServer();
        const string booking = "<a href='https://www.bokadirekt.se/places/test'>Boka tid</a>";
        server.HtmlPages["/"] = Page("sv", booking + "<a href='/kontakt'>Kontakt</a><a href='/en/home'>English</a>");
        server.HtmlPages["/kontakt"] = Page("sv", booking);
        server.HtmlPages["/en/home"] = Page("en", Form);
        var result = await Scan(server, new RecordingForms());
        Assert.Equal(FormScanStatus.Completed, result.FormStatus);
        Assert.DoesNotContain(result.FormObservations, form => !form.IsStandalone);
        var link = Assert.Single(result.BookingObservations);
        Assert.Equal("Bokadirekt", link.ProviderName);
        Assert.Equal("sv", link.PageLanguage);
        Assert.Null(link.LanguageFallbackFrom);
        Assert.Equal(2, link.SourcePageUrls.Count);
        Assert.DoesNotContain("/en/home", server.ReceivedPaths);
    }

    private static async Task<GDPRScanner.Application.Models.Scanning.WebsiteScanResult> Scan(
        PolicyTestServer server, RecordingForms recording, string path = "/")
    {
        var detector = new Mock<IConsentPageScanner>();
        detector.Setup(value => value.ScanPageAsync(It.IsAny<Guid>(), It.IsAny<IPage>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, IPage _, CancellationToken _) => Task.FromResult(new ConsentScanResult
            { Observation = new ConsentObservation { ScanId = id, DetectionStatus = ConsentDetectionStatus.NotDetected } }));
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync,
            consentScanner: detector.Object, playwrightFormScanner: recording);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        return await scanner.ScanAsync(Guid.NewGuid(), server.Origin + path, deadline.Token);
    }

    private sealed class RecordingForms : IPlaywrightFormScanner
    {
        private readonly PlaywrightFormScanner _scanner = new(new FormFieldClassifier());
        public List<string> Pages { get; } = [];

        public Task<IReadOnlyList<FormObservation>> ScanPageAsync(
            Guid scanId, IPage page, string pageUrl, CancellationToken cancellationToken = default)
        {
            Pages.Add(pageUrl);
            return _scanner.ScanPageAsync(scanId, page, pageUrl, cancellationToken);
        }
    }
}
