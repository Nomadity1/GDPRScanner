using GDPRScanner.Application.Services.ThirdParties;

using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Domain.Enums.Network;

namespace GDPRScanner.Application.Tests.ThirdParties;

public class ThirdPartyDomainAggregatorTests
{
    private static CookieObservation Cookie(string domain, ConsentState state = ConsentState.BeforeConsent,
        CookiePartyType party = CookiePartyType.ThirdParty, string name = "cookie") =>
        new(name, domain, "/", true, true, "Lax", null, state, party);

    private static NetworkRequestObservation Request(string domain, ConsentState state = ConsentState.BeforeConsent,
        NetworkPartyType party = NetworkPartyType.ThirdParty, int count = 1, string resource = "fetch") =>
        new("https://" + domain + "/resource", domain, resource, state, party, count);

    [Fact]
    public void OnlyConfirmedThirdPartyObservations_AreIncludedFromBothSources()
    {
        var result = new ThirdPartyDomainAggregator().Aggregate(
            [Cookie("cookie.vendor.example"), Cookie("first.example", party: CookiePartyType.FirstParty),
                Cookie("uncertain.example", party: CookiePartyType.Unknown)],
            [Request("api.vendor.example"), Request("other-first.example", party: NetworkPartyType.FirstParty),
                Request("other-uncertain.example", party: NetworkPartyType.Unknown)]);

        Assert.Equal(new[] { "api.vendor.example", "cookie.vendor.example" }, result.Select(item => item.Domain));
    }

    [Fact]
    public void RepeatedRequestsAndCookies_ShareOneDomainWithoutChangingRawObservations()
    {
        var cookie = Cookie(".VENDOR.example", name: "session");
        var repeated = Request("vendor.example", count: 20);
        var result = new ThirdPartyDomainAggregator().Aggregate(
            [cookie, Cookie("vendor.example", name: "preferences")],
            [repeated, Request("VENDOR.EXAMPLE.", resource: "script")]);

        var domain = Assert.Single(result);
        Assert.Equal("vendor.example", domain.Domain);
        Assert.Equal(ConsentState.BeforeConsent, domain.ConsentState);
        Assert.Equal(".VENDOR.example", cookie.Domain);
        Assert.Equal(20, repeated.OccurrenceCount);
    }

    [Fact]
    public void SameDomainInDifferentScenarios_PreservesEachConsentState()
    {
        var result = new ThirdPartyDomainAggregator().Aggregate(
            [Cookie("vendor.example", ConsentState.BeforeConsent), Cookie("vendor.example", ConsentState.Rejected)],
            [Request("vendor.example", ConsentState.Accepted), Request("vendor.example", ConsentState.Rejected)]);

        Assert.Equal(3, result.Count);
        Assert.Equal(new[] { ConsentState.BeforeConsent, ConsentState.Rejected, ConsentState.Accepted },
            result.Select(item => item.ConsentState));
        Assert.All(result, item => Assert.Equal("vendor.example", item.Domain));
    }

    [Fact]
    public void UnknownService_IsKeptWithoutInventingNameOrCategory()
    {
        var result = new ThirdPartyDomainAggregator().Aggregate([], [Request("unknown-vendor.example")]);

        var domain = Assert.Single(result);
        Assert.Equal("unknown-vendor.example", domain.Domain);
        Assert.Null(domain.ServiceName);
        Assert.Null(domain.ServiceCategory);
    }

    [Fact]
    public void DistinctSubdomains_AreNotCollapsedToOneRegistrableDomain()
    {
        var result = new ThirdPartyDomainAggregator().Aggregate(
            [Cookie("analytics.vendor.example")], [Request("cdn.vendor.example")]);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, item => item.Domain == "analytics.vendor.example");
        Assert.Contains(result, item => item.Domain == "cdn.vendor.example");
    }

    [Fact]
    public void UnicodeAndPunycodeSpellings_AreTheSameHostname()
    {
        var result = new ThirdPartyDomainAggregator().Aggregate(
            [Cookie(".BÜCHER.example")], [Request("xn--bcher-kva.example")]);

        Assert.Equal("xn--bcher-kva.example", Assert.Single(result).Domain);
    }

    [Theory]
    [InlineData("not a hostname")]
    [InlineData("https://vendor.example")]
    [InlineData("vendor.example/path")]
    [InlineData("127.0.0.1")]
    [InlineData(".")]
    public void UnusableHostnames_DoNotProduceGuessedDomains(string hostname)
    {
        var result = new ThirdPartyDomainAggregator().Aggregate([Cookie(hostname)], []);
        Assert.Empty(result);
    }

    [Fact]
    public void NoThirdPartyObservations_ProducesAnEmptySummary()
    {
        var result = new ThirdPartyDomainAggregator().Aggregate([], []);
        Assert.Empty(result);
    }
}
