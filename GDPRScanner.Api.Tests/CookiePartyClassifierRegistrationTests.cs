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
        Assert.Same(first.ServiceProvider.GetRequiredService<IRegistrableDomainResolver>(),
            second.ServiceProvider.GetRequiredService<IRegistrableDomainResolver>());
    }
}
