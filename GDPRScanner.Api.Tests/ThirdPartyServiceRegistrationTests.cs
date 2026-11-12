using GDPRScanner.Application.Abstractions.ThirdParties;

using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Network;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

public class ThirdPartyServiceRegistrationTests
{
    [Fact]
    public async Task Api_ResolvesAggregatorAndRegistry_AndEnrichesConfirmedThirdPartyDomains()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var scope = factory.Services.CreateScope();
        var aggregator = scope.ServiceProvider.GetRequiredService<IThirdPartyDomainAggregator>();
        var result = aggregator.Aggregate([], [new NetworkRequestObservation(
            "https://player.vimeo.com/video/1", "player.vimeo.com", "document", ConsentState.Accepted,
            NetworkPartyType.ThirdParty)]);

        var observed = Assert.Single(result);
        Assert.Equal("player.vimeo.com", observed.Domain);
        Assert.Equal(ConsentState.Accepted, observed.ConsentState);
        Assert.Equal("Vimeo", observed.ServiceName);
        Assert.Equal("Video", observed.ServiceCategory);
        Assert.Equal(1, observed.ObservationCount);
        Assert.Equal(1, observed.RequestCount);
        Assert.NotNull(observed.KnownService);
    }
}
