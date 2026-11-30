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
