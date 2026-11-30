using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Infrastructure.Scanning.Forms;

namespace GDPRScanner.Infrastructure.Tests.Forms;

[Trait("Category", "BrowserIntegration")]
public sealed class BookingDiscoveryTests(FormPrivacyBrowser fixture) : IClassFixture<FormPrivacyBrowser>
{
    private const string Source = "https://example.com/contact";

    [Fact]
    public async Task ExternalLinksAreDeduplicatedWithoutBecomingFormsOrBeingFollowed()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <a href="https://www.bokadirekt.se/places/salong-123">Boka tid</a>
            <a href="https://www.bokadirekt.se/places/salong-123"><img alt="Boka tid"></a>
            <a href="https://app.bokabord.se/reservation/?hash=123">Boka bord</a>
            <a href="https://www.bokadirekt.se/support">Support</a>
            <a href="https://example.com/privacy">Integritetspolicy</a>
            <a hidden href="https://www.bokadirekt.se/places/hidden">Boka</a>
            """);
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(Guid.NewGuid(), page, Source);
        var links = await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, forms, default);
        Assert.Empty(forms);
        Assert.Equal(2, links.Count);
        Assert.All(links, link =>
        {
            Assert.True(link.IsExternal);
            Assert.Equal("LinkOnly", link.InspectionStatus);
            Assert.Empty(link.RelatedFormIds);
        });
        Assert.Contains(links, link => link.ProviderName == "Bokadirekt");
        Assert.Contains(links, link => link.ProviderName == "BokaBord");
        Assert.Equal("about:blank", page.Url);
    }

    [Fact]
    public async Task BookingControlsAreReportedWithoutClickingAndUnrelatedButtonsAreIgnored()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <script>window.clicks = 0</script>
            <button onclick="window.clicks++">Boka bord</button>
            <a href="#" onclick="window.clicks++">Boka tid</a>
            <button>Accept cookies</button>
            <a href="mailto:booking@example.com">Boka via e-post</a>
            <form><button>Book appointment</button></form>
            """);
        var links = await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, [], default);
        Assert.Equal(2, links.Count);
        Assert.All(links, link => { Assert.Equal("Control", link.Kind); Assert.Equal("InteractionRequired", link.InspectionStatus); Assert.Null(link.TargetUrl); });
        Assert.Equal(0, await page.EvaluateAsync<int>("window.clicks"));
    }

    [Fact]
    public async Task AlreadyLoadedBookingFramePreservesFieldsAndAssociatesThemWithTheWidget()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        await context.RouteAsync("https://www.bokadirekt.se/**", route => route.FulfillAsync(new()
        {
            ContentType = "text/html",
            Body = "<form aria-label='Boka tid' action='/confirm'><label>E-post<input type='email' name='email' required></label><a href='/privacy'>Integritetspolicy</a></form>"
        }));
        var page = await context.NewPageAsync();
        await page.SetContentAsync("<iframe title='Boka tid' src='https://www.bokadirekt.se/places/test'></iframe>");
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(Guid.NewGuid(), page, Source);
        var form = Assert.Single(forms);
        Assert.True(form.IsEmbedded);
        Assert.Equal(Source, form.SourcePageUrl);
        Assert.Equal("https://www.bokadirekt.se/confirm", form.Action);
        Assert.Equal("Booking", form.Identification?.Purpose);
        Assert.True(Assert.Single(form.FieldObservations).IsRequired);
        Assert.True(form.PrivacyInformationCheckCompleted);
        Assert.True(form.PrivacyLinkFound);
        Assert.Equal("https://www.bokadirekt.se/privacy", form.PrivacyInformation?.PolicyUrl);
        var widget = Assert.Single(await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, forms, default));
        Assert.Equal("Embedded", widget.Kind);
        Assert.Equal("FieldsRead", widget.InspectionStatus);
        Assert.Equal("Bokadirekt", widget.ProviderName);
        Assert.Equal(form.FormId, Assert.Single(widget.RelatedFormIds));
    }

    [Fact]
    public async Task LazyBookingFrameIsNotConfusedWithInspectedFieldsOrAnUnrelatedFrame()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <iframe data-src="https://www.bokadirekt.se/places/lazy"></iframe>
            <iframe title="Video" srcdoc="<form><input name='ignored'></form>"></iframe>
            """);
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(Guid.NewGuid(), page, Source);
        Assert.Empty(forms);
        var widget = Assert.Single(await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, forms, default));
        Assert.Equal("Unavailable", widget.InspectionStatus);
        Assert.Equal("Bokadirekt", widget.ProviderName);
        Assert.Empty(widget.RelatedFormIds);
    }

    [Theory]
    [InlineData("<p>Select a date</p>")]
    [InlineData("<form aria-label='Booking'></form>")]
    public async Task ABookingWidgetWithoutCurrentFieldsDoesNotClaimFieldsWereRead(string content)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync($"<iframe title='Booking' srcdoc=\"{System.Net.WebUtility.HtmlEncode(content)}\"></iframe>");
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(Guid.NewGuid(), page, Source);
        Assert.DoesNotContain(forms, form => form.FieldObservations.Count > 0);
        var widget = Assert.Single(await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, forms, default));
        Assert.Equal("NoFieldsRead", widget.InspectionStatus);
    }

    [Theory]
    [InlineData("Boka tid", "Booking")]
    [InlineData("Kontakta oss", "Contact")]
    public async Task NativeFormsUseTheSameFieldAndPrivacyAnalysis(string label, string purpose)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync($"<base href='{Source}'><form aria-label='{label}'><input name='email' type='email' required><a href='/privacy'>Integritetspolicy</a></form>");
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(Guid.NewGuid(), page, Source);
        var form = Assert.Single(forms);
        Assert.False(form.IsEmbedded);
        Assert.False(form.IsStandalone);
        Assert.Equal(purpose, form.Identification?.Purpose);
        Assert.Equal("Email", Assert.Single(form.FieldObservations).Category.ToString());
        Assert.True(form.FieldObservations[0].IsRequired);
        Assert.True(form.PrivacyInformationCheckCompleted);
        Assert.True(form.PrivacyLinkFound);
        Assert.Empty(await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, forms, default));
    }

    [Fact]
    public async Task FaqQuestionsAndDisclosuresAreNotBookingActions()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <button>Kan jag boka konsultation innan jag bestämmer mig?</button>
            <div role="button">How can I book an appointment?</div>
            <button aria-expanded="false" aria-controls="answer">Boka tid</button><p id="answer">An answer</p>
            <div class="faq"><button>Boka konsultation</button></div>
            <a href="/faq/booking">Booking FAQ</a>
            <button aria-haspopup="dialog" aria-expanded="false">Book now</button>
            """);
        var routes = await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, [], default);
        var route = Assert.Single(routes);
        Assert.Equal("Book now", route.Label);
        Assert.Equal("InteractionRequired", route.InspectionStatus);
        Assert.Null(route.ProviderName);
        Assert.Equal("button", route.ElementTag);
    }

    [Fact]
    public async Task DifferentDestinationsAndObservedElementTypesAreRetainedWithoutInferringUnknownTargets()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <a href="https://www.bokadirekt.se/places/one">Boka tid</a>
            <button data-booking-url="https://www.bokadirekt.se/places/one">Boka salong ett</button>
            <a href="https://www.bokadirekt.se/places/two">Boka salong två</a>
            <button aria-haspopup="dialog">Boka besök</button>
            """);
        var routes = await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, [], default);
        Assert.Equal(4, routes.Count);
        Assert.Equal(2, routes.Where(route => route.ProviderName == "Bokadirekt").Select(route => route.TargetUrl).Distinct().Count());
        Assert.Contains(routes, route => route.ElementTag == "a" && route.TargetSource == "href");
        Assert.Contains(routes, route => route.ElementTag == "button" && route.TargetSource == "data-booking-url");
        var unknown = Assert.Single(routes, route => route.TargetUrl is null);
        Assert.Null(unknown.ProviderName);
        Assert.False(unknown.IsExternal);
    }

    [Theory]
    [InlineData("https://www.bokadirekt.se/places/test", "Bokadirekt")]
    [InlineData("https://bokadirekt.se/places/test", "Bokadirekt")]
    [InlineData("https://bokadirekt.se.evil.example/places/test", null)]
    [InlineData("https://fakebokadirekt.se/places/test", null)]
    [InlineData("https://business.bokadirekt.se/", null)]
    [InlineData("https://app.bokabord.se/reservation/", "BokaBord")]
    public void ProviderMatchingUsesRealHostBoundaries(string url, string? expected)
        => Assert.Equal(expected, ExternalFormServiceRegistry.Find(new Uri(url))?.Name);

    [Theory]
    [InlineData("https://booking.example.com/", "https://www.example.com/", false)]
    [InlineData("https://www.bokadirekt.se/places/test", "https://example.com/", true)]
    [InlineData("https://tenant-two.github.io/booking", "https://tenant-one.github.io/", true)]
    public void ExternalUsesExistingSiteDomainRules(string target, string source, bool expected)
        => Assert.Equal(expected, ExternalFormServiceSignals.IsExternal(new Uri(target), source));

    [Fact]
    public async Task CancellationDoesNotProduceAnEmptyCompletedBookingResult()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, [], stop.Token));
    }
}
