using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Domains;
using GDPRScanner.Domain.Enums.Cookies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GDPRScanner.Api.Tests;

public class CookiePartyClassifierRegistrationTests
{
    [Fact]
    public async Task Api_ResolvesClassifierWithEmbeddedRules_AndSharesTheResolver()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        var classifier = first.ServiceProvider.GetRequiredService<ICookiePartyClassifier>();
        Assert.Equal(CookiePartyType.FirstParty, classifier.Classify(".example.co.uk", "https://www.example.co.uk/"));
        Assert.Equal(CookiePartyType.ThirdParty, classifier.Classify("bob.github.io", "https://alice.github.io/"));
        var network = first.ServiceProvider.GetRequiredService<GDPRScanner.Application.Abstractions.Network.INetworkPartyClassifier>();
        Assert.Equal(GDPRScanner.Domain.Enums.Network.NetworkPartyType.FirstParty,
            network.Classify("https://cdn.example.co.uk/script.js", "https://www.example.co.uk/"));
        Assert.Equal(GDPRScanner.Domain.Enums.Network.NetworkPartyType.ThirdParty,
            network.Classify("https://bob.github.io/script.js", "https://alice.github.io/"));
        Assert.Equal(GDPRScanner.Domain.Enums.Network.NetworkPartyType.Unknown,
            network.Classify("/relative", "https://example.com/"));
        Assert.Same(first.ServiceProvider.GetRequiredService<IDomainPartyClassifier>(),
            second.ServiceProvider.GetRequiredService<IDomainPartyClassifier>());
        Assert.Same(first.ServiceProvider.GetRequiredService<IRegistrableDomainResolver>(),
            second.ServiceProvider.GetRequiredService<IRegistrableDomainResolver>());
    }
}
