using GDPRScanner.Application.Services.ThirdParties;

using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Domain.Enums.Network;

namespace GDPRScanner.Application.Tests.ThirdParties;

public class ThirdPartyDomainAggregatorTests
{
    private static ThirdPartyDomainAggregator CreateAggregator() => new(new KnownThirdPartyServiceRegistry());

    private static CookieObservation Cookie(string domain, ConsentState state = ConsentState.BeforeConsent,
        CookiePartyType party = CookiePartyType.ThirdParty, string name = "cookie") =>
        new(name, domain, "/", true, true, "Lax", null, state, party);

    private static NetworkRequestObservation Request(string domain, ConsentState state = ConsentState.BeforeConsent,
        NetworkPartyType party = NetworkPartyType.ThirdParty, int count = 1, string resource = "fetch") =>
        new("https://" + domain + "/resource", domain, resource, state, party, count);

    [Fact]
    public void OnlyConfirmedThirdPartyObservations_AreIncludedFromBothSources()
    {
        var result = CreateAggregator().Aggregate(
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
        var result = CreateAggregator().Aggregate(
            [cookie, Cookie("vendor.example", name: "preferences")],
            [repeated, Request("VENDOR.EXAMPLE.", resource: "script")]);

        var domain = Assert.Single(result);
        Assert.Equal("vendor.example", domain.Domain);
        Assert.Equal(ConsentState.BeforeConsent, domain.ConsentState);
        Assert.Equal(4, domain.ObservationCount);
        Assert.Equal(21, domain.RequestCount);
        Assert.Equal(".VENDOR.example", cookie.Domain);
        Assert.Equal(20, repeated.OccurrenceCount);
    }

    [Fact]
    public void SameDomainInDifferentScenarios_PreservesEachConsentState()
    {
        var result = CreateAggregator().Aggregate(
            [Cookie("vendor.example", ConsentState.BeforeConsent), Cookie("vendor.example", ConsentState.Rejected)],
            [Request("vendor.example", ConsentState.Accepted), Request("vendor.example", ConsentState.Rejected)]);

        Assert.Equal(3, result.Count);
        Assert.Equal(new[] { ConsentState.BeforeConsent, ConsentState.Rejected, ConsentState.Accepted },
            result.Select(item => item.ConsentState));
        Assert.All(result, item => Assert.Equal("vendor.example", item.Domain));
        var before = Assert.Single(result, item => item.ConsentState == ConsentState.BeforeConsent);
        var rejected = Assert.Single(result, item => item.ConsentState == ConsentState.Rejected);
        var accepted = Assert.Single(result, item => item.ConsentState == ConsentState.Accepted);
        Assert.Equal((1, 0), (before.ObservationCount, before.RequestCount));
        Assert.Equal((2, 1), (rejected.ObservationCount, rejected.RequestCount));
        Assert.Equal((1, 1), (accepted.ObservationCount, accepted.RequestCount));
    }

    [Fact]
    public void UnknownService_IsKeptWithoutInventingNameOrCategory()
    {
        var result = CreateAggregator().Aggregate([], [Request("unknown-vendor.example")]);

        var domain = Assert.Single(result);
        Assert.Equal("unknown-vendor.example", domain.Domain);
        Assert.Null(domain.ServiceName);
        Assert.Null(domain.ServiceCategory);
    }

    [Fact]
    public void DistinctSubdomains_AreNotCollapsedToOneRegistrableDomain()
    {
        var result = CreateAggregator().Aggregate(
            [Cookie("analytics.vendor.example")], [Request("cdn.vendor.example")]);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, item => item.Domain == "analytics.vendor.example");
        Assert.Contains(result, item => item.Domain == "cdn.vendor.example");
    }

    [Fact]
    public void UnicodeAndPunycodeSpellings_AreTheSameHostname()
    {
        var result = CreateAggregator().Aggregate(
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
        var result = CreateAggregator().Aggregate([Cookie(hostname)], []);
        Assert.Empty(result);
    }

    [Fact]
    public void NoThirdPartyObservations_ProducesAnEmptySummary()
    {
        var result = CreateAggregator().Aggregate([], []);
        Assert.Empty(result);
    }

    [Theory]
    [InlineData(ConsentState.BeforeConsent)]
    [InlineData(ConsentState.Rejected)]
    [InlineData(ConsentState.Accepted)]
    public void KnownService_IsEnrichedAfterDeduplication_WithoutChangingScenario(ConsentState state)
    {
        var result = CreateAggregator().Aggregate(
            [Cookie(".WWW.GOOGLE-ANALYTICS.COM", state)],
            [Request("www.google-analytics.com", state, count: 10)]);

        var domain = Assert.Single(result);
        Assert.Equal("www.google-analytics.com", domain.Domain);
        Assert.Equal(state, domain.ConsentState);
        Assert.Equal("Google Analytics", domain.ServiceName);
        Assert.Equal("Analytics", domain.ServiceCategory);
        Assert.NotNull(domain.KnownService);
        Assert.Contains("google-analytics.com", domain.KnownService.Domains);
        Assert.Equal(2, domain.ObservationCount);
        Assert.Equal(10, domain.RequestCount);
    }

    [Fact]
    public void KnownAndUnknownServices_AreBothRetained()
    {
        var result = CreateAggregator().Aggregate([], [Request("player.vimeo.com"), Request("unknown-vendor.example")]);

        Assert.Equal(2, result.Count);
        var known = Assert.Single(result, item => item.Domain == "player.vimeo.com");
        Assert.Equal("Vimeo", known.ServiceName);
        Assert.Equal("Video", known.ServiceCategory);
        var unknown = Assert.Single(result, item => item.Domain == "unknown-vendor.example");
        Assert.Null(unknown.ServiceName);
        Assert.Null(unknown.ServiceCategory);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RegistryEntry_DoesNotOverrideFirstPartyOrUnknownClassification(bool unknown)
    {
        var cookies = Cookie("youtube.com", party: unknown ? CookiePartyType.Unknown : CookiePartyType.FirstParty);
        var request = Request("youtube.com", party: unknown ? NetworkPartyType.Unknown : NetworkPartyType.FirstParty);

        Assert.Empty(CreateAggregator().Aggregate([cookies], [request]));
    }

    [Fact]
    public void CookieOnlyDomain_HasObservationsButNoRequests()
    {
        var result = CreateAggregator().Aggregate(
            [Cookie("vendor.example", name: "one"), Cookie(".vendor.example", name: "two")], []);

        var domain = Assert.Single(result);
        Assert.Equal(2, domain.ObservationCount);
        Assert.Equal(0, domain.RequestCount);
        Assert.Null(domain.KnownService);
    }

    [Fact]
    public void NetworkOnlyDomain_PreservesRepeatedRequestTotalsAcrossResourceTypes()
    {
        var result = CreateAggregator().Aggregate([], [
            Request("vendor.example", count: 20, resource: "fetch"),
            Request("vendor.example", count: 7, resource: "script")]);

        var domain = Assert.Single(result);
        Assert.Equal(2, domain.ObservationCount);
        Assert.Equal(27, domain.RequestCount);
    }

    [Fact]
    public void FirstPartyAndUnknownObservations_DoNotInflateThirdPartyCounts()
    {
        var result = CreateAggregator().Aggregate(
            [Cookie("vendor.example"), Cookie("vendor.example", party: CookiePartyType.Unknown)],
            [Request("vendor.example", count: 3),
                Request("vendor.example", party: NetworkPartyType.FirstParty, count: 100)]);

        var domain = Assert.Single(result);
        Assert.Equal(2, domain.ObservationCount);
        Assert.Equal(3, domain.RequestCount);
    }

    [Fact]
    public void RequestCountOverflow_IsRejectedRatherThanWrappingToANegativeTotal()
    {
        Assert.Throws<OverflowException>(() => CreateAggregator().Aggregate([], [
            Request("vendor.example", count: int.MaxValue), Request("vendor.example")]));
    }

}
