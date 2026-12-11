using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Infrastructure.Scanning.Forms;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Infrastructure.Tests.Forms;

[Trait("Category", "BrowserIntegration")]
public sealed class ExternalFormServiceTests(FormPrivacyBrowser fixture) : IClassFixture<FormPrivacyBrowser>
{
    private const string Source = "https://example.com/";

    [Theory]
    [InlineData("https://www.foodora.se/restaurant/s7py/stockholm-pizza", "Foodora")]
    [InlineData("https://www.foodora.se/en/restaurant/s7py/stockholm-pizza", "Foodora")]
    [InlineData("https://wolt.com/sv/swe/stockholm/restaurant/pizza-08", "Wolt")]
    [InlineData("https://wolt.com/en/swe/stockholm/restaurant/pizza-08", "Wolt")]
    public void ConsumerRestaurantDestinationsIdentifyOrderingWithoutRequiringActionText(string url, string provider)
    {
        var signal = ExternalFormServiceSignals.Identify(new Uri(url), provider);
        Assert.NotNull(signal);
        Assert.Equal(provider, signal.ProviderName);
        Assert.Equal(ExternalFormPurpose.Ordering, signal.Purpose);
        Assert.Equal("Destination", signal.PurposeSource);
    }

    [Theory]
    [InlineData("https://www.foodora.se/", "Foodora")]
    [InlineData("https://wolt.com/sv/swe", "Wolt")]
    [InlineData("https://www.foodora.se/support", "Beställ mat")]
    [InlineData("https://wolt.com/sv/swe/stockholm/blog/ordering", "Order food")]
    [InlineData("https://www.foodora.se/restaurant/s7py/test", "Privacy policy")]
    [InlineData("https://foodora.se.evil.example/restaurant/s7py/test", "Foodora")]
    [InlineData("https://fakefoodora.se/restaurant/s7py/test", "Foodora")]
    [InlineData("https://life.wolt.com/sv/swe/stockholm/restaurant/test", "Wolt")]
    public void LogosInformationSupportAndSpoofedHostsAreNotConfirmedOrderingFlows(string url, string label)
        => Assert.Null(ExternalFormServiceSignals.Identify(new Uri(url), label));

    [Theory]
    [InlineData("https://module.lafourchette.com/sv_SE/module/200027-e4b5e")]
    [InlineData("https://module.lafourchette.com/en_GB/module/123-test/?origin=website")]
    public void TitlelessTheForkModuleUrlsIdentifyBooking(string url)
    {
        var signal = ExternalFormServiceSignals.Identify(new Uri(url), null, embedded: true);
        Assert.NotNull(signal);
        Assert.Equal("TheFork", signal.ProviderName);
        Assert.Equal(ExternalFormPurpose.Booking, signal.Purpose);
        Assert.Equal("Destination", signal.PurposeSource);
    }

    [Theory]
    [InlineData("https://module.lafourchette.com/")]
    [InlineData("https://module.lafourchette.com/sv_SE/module/")]
    [InlineData("https://module.lafourchette.com/sv_SE/module/123/help")]
    [InlineData("https://module.lafourchette.com/privacy")]
    [InlineData("https://module.lafourchette.com.evil.example/sv_SE/module/123-test")]
    [InlineData("https://fakemodule.lafourchette.com/sv_SE/module/123-test")]
    public void InvalidOrSpoofedModuleUrlsAreNotConfirmedBookingServices(string url)
        => Assert.Null(ExternalFormServiceSignals.Identify(new Uri(url), null, embedded: true));

    [Theory]
    [InlineData("Beställ för avhämtning")]
    [InlineData("Beställ avhämtning")]
    [InlineData("Order for pickup")]
    [InlineData("Order for pick-up")]
    [InlineData("Order for collection")]
    public void PickupNeedsFoodWidgetContextBeforeItIsClassifiedAsFoodOrdering(string label)
    {
        var generic = ExternalFormServiceSignals.Identify(null, label);
        Assert.NotNull(generic);
        Assert.Equal(ExternalFormPurpose.Unknown, generic.Purpose);
        var widget = ExternalFormServiceSignals.Identify(null, label, foodOrderingWidget: true);
        Assert.NotNull(widget);
        Assert.Equal(ExternalFormPurpose.Ordering, widget.Purpose);
        Assert.Equal("ElementContext", widget.PurposeSource);
        Assert.Null(widget.ProviderName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TitlelessBookingFramesRemainObservableWhenLazyOrBlocked(bool lazy)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var externalRequests = 0;
        await context.RouteAsync("https://module.lafourchette.com/**", route =>
        {
            externalRequests++;
            return route.FulfillAsync(new() { Status = 403, ContentType = "text/html", Body = "<p>Not available</p>" });
        });
        var page = await context.NewPageAsync();
        await page.SetContentAsync($"""
            <form aria-label="Kontaktformulär"><input name="email" type="email"><button>Skicka</button></form>
            <iframe {(lazy ? "data-src" : "src")}="https://module.lafourchette.com/sv_SE/module/200027-e4b5e"></iframe>
            """);
        var scanId = Guid.NewGuid();
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(scanId, page, Source);
        Assert.Single(forms);
        Assert.False(forms[0].IsEmbedded);
        var requestsBeforeDiscovery = externalRequests;
        var widget = Assert.Single(await ExternalFormServiceDiscovery.ObserveAsync(scanId, page, Source, forms, default));
        Assert.Equal("TheFork", widget.ProviderName);
        Assert.Equal("Embedded", widget.Kind);
        Assert.True(widget.IsExternal);
        Assert.Equal(ExternalFormPurpose.Booking, widget.Purpose);
        Assert.Equal(lazy ? "Unavailable" : "NoFieldsRead", widget.InspectionStatus);
        Assert.Empty(widget.RelatedFormIds);
        Assert.Equal(requestsBeforeDiscovery, externalRequests);
        Assert.Equal("about:blank", page.Url);
    }

    [Fact]
    public async Task PickupSpanWidgetsAreReportedWithoutClickingOrInventingADestination()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <script>window.clicks = 0</script>
            <span class="glf-button" data-glf-cuid="company" data-glf-ruid="restaurant" onclick="window.clicks++">Beställ för avhämtning</span>
            <span class="glf-button" data-glf-cuid="company" data-glf-ruid="restaurant" onclick="window.clicks++">Beställ för avhämtning</span>
            <span>Beställ för avhämtning</span>
            <span onclick="window.clicks++">Beställ mat</span>
            <span data-glf-cuid="company">Beställ för avhämtning</span>
            <span data-glf-cuid="company" data-glf-ruid=" ">Beställ för avhämtning</span>
            <span hidden data-glf-cuid="company" data-glf-ruid="hidden">Beställ för avhämtning</span>
            <div aria-hidden="true"><span data-glf-cuid="company" data-glf-ruid="hidden">Beställ för avhämtning</span></div>
            <span data-glf-cuid="company" data-glf-ruid="faq" aria-expanded="false">Beställ för avhämtning</span>
            <span data-glf-cuid="company" data-glf-ruid="guide">Beställ vår GDPR-guide</span>
            <form><span data-glf-cuid="company" data-glf-ruid="form">Beställ för avhämtning</span></form>
            """);
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(Guid.NewGuid(), page, Source);
        Assert.DoesNotContain(forms, form => form.FieldObservations.Count > 0);
        var widget = Assert.Single(await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, forms, default));
        Assert.Equal("Beställ för avhämtning", widget.Label);
        Assert.Equal("span", widget.ElementTag);
        Assert.Equal("Control", widget.Kind);
        Assert.Equal(ExternalFormPurpose.Ordering, widget.Purpose);
        Assert.Equal("ElementContext", widget.PurposeSource);
        Assert.Equal("InteractionRequired", widget.InspectionStatus);
        Assert.Null(widget.TargetUrl);
        Assert.Null(widget.ProviderName);
        Assert.False(widget.IsExternal);
        Assert.Empty(widget.RelatedFormIds);
        Assert.Equal(0, await page.EvaluateAsync<int>("window.clicks"));
        Assert.Equal("about:blank", page.Url);
    }

    [Fact]
    public async Task BookingAndFoodOrderingShareDiscoveryWithoutNavigationOrSyntheticForms()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <a href="https://www.bokadirekt.se/places/salon">Boka tid</a>
            <a href="https://www.foodora.se/restaurant/s7py/stockholm-pizza">Beställ mat</a>
            <button data-order-url="https://www.foodora.se/restaurant/s7py/stockholm-pizza">Beställ pizza</button>
            <a href="https://wolt.com/sv/swe/stockholm/restaurant/pizza-08">Wolt</a>
            <button>Beställ mat</button>
            <button aria-expanded="false">Hur beställer jag mat?</button>
            <a href="https://www.foodora.se/support">Support</a>
            """);
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(Guid.NewGuid(), page, Source);
        Assert.Empty(forms);
        var routes = await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, forms, default);
        Assert.Equal(5, routes.Count);
        Assert.Single(routes, route => route.Purpose == ExternalFormPurpose.Booking);
        Assert.Equal(4, routes.Count(route => route.Purpose == ExternalFormPurpose.Ordering));
        var unknown = Assert.Single(routes, route => route.TargetUrl is null);
        Assert.Null(unknown.ProviderName);
        Assert.False(unknown.IsExternal);
        Assert.Equal("InteractionRequired", unknown.InspectionStatus);
        Assert.Contains(routes, route => route.TargetSource == "data-order-url");
        Assert.Equal("about:blank", page.Url);
    }

    [Theory]
    [InlineData("Beställ mat", ExternalFormPurpose.Ordering)]
    [InlineData("Order food", ExternalFormPurpose.Ordering)]
    [InlineData("Order online", ExternalFormPurpose.Unknown)]
    [InlineData("Boka bord och beställ mat", ExternalFormPurpose.Unknown)]
    public void UnknownTargetsNeverInheritAnObservedProviderOrAnUnprovenFoodPurpose(string label, ExternalFormPurpose purpose)
    {
        var signal = ExternalFormServiceSignals.Identify(null, label);
        Assert.NotNull(signal);
        Assert.Null(signal.ProviderName);
        Assert.Equal(purpose, signal.Purpose);
    }

    [Theory]
    [InlineData("Kan jag beställa mat innan jag bestämmer mig?")]
    [InlineData("How can I order food?")]
    [InlineData("Beställ vår GDPR-guide")]
    [InlineData("Prenumerera på nyhetsbrev")]
    public void QuestionsAndOutOfScopeFlowsAreNotInferredFromWordsAlone(string label)
        => Assert.Null(ExternalFormServiceSignals.Identify(null, label));

    [Fact]
    public async Task NativeOrderingFormsUseTheExistingFieldAndPrivacyAnalysis()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <base href="https://example.com/">
            <form aria-label="Beställ mat">
              <label>E-post<input type="email" name="email" required></label>
              <a href="/privacy">Integritetspolicy</a>
              <button>Beställ mat</button>
            </form>
            """);
        var form = Assert.Single(await new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(Guid.NewGuid(), page, Source));
        Assert.False(form.IsStandalone);
        Assert.False(form.IsEmbedded);
        Assert.Equal("Ordering", form.Identification?.Purpose);
        Assert.True(Assert.Single(form.FieldObservations).IsRequired);
        Assert.True(form.PrivacyInformationCheckCompleted);
        Assert.True(form.PrivacyLinkFound);
        Assert.Empty(await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, [form], default));
    }

    [Fact]
    public async Task LoadedOrderingWidgetsUseTheSameFormInspectionAndUnreadWidgetsRemainUninspected()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        await context.RouteAsync("https://www.foodora.se/**", route => route.FulfillAsync(new()
        {
            ContentType = "text/html",
            Body = "<form aria-label='Order food'><input type='email' required><a href='/privacy'>Privacy policy</a></form>"
        }));
        var page = await context.NewPageAsync();
        await page.SetContentAsync("""
            <iframe title="Beställ mat" src="https://www.foodora.se/restaurant/s7py/test"></iframe>
            <iframe data-src="https://wolt.com/sv/swe/stockholm/restaurant/pizza-08"></iframe>
            """);
        var forms = await new PlaywrightFormScanner(new FormFieldClassifier()).ScanPageAsync(Guid.NewGuid(), page, Source);
        var form = Assert.Single(forms);
        Assert.True(form.IsEmbedded);
        Assert.Equal("Ordering", form.Identification?.Purpose);
        Assert.True(form.PrivacyInformationCheckCompleted);
        var routes = await ExternalFormServiceDiscovery.ObserveAsync(Guid.NewGuid(), page, Source, forms, default);
        Assert.Equal(2, routes.Count);
        var read = Assert.Single(routes, route => route.ProviderName == "Foodora");
        Assert.Equal("FieldsRead", read.InspectionStatus);
        Assert.Contains(form.FormId, read.RelatedFormIds);
        var unread = Assert.Single(routes, route => route.ProviderName == "Wolt");
        Assert.Equal("Unavailable", unread.InspectionStatus);
        Assert.Empty(unread.RelatedFormIds);
        Assert.All(routes, route => Assert.Equal(ExternalFormPurpose.Ordering, route.Purpose));
    }
}
