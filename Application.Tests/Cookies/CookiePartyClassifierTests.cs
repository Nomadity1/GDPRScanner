using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Application.Abstractions.Domains;
using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Domain.Enums.Cookies;
using Moq;

namespace GDPRScanner.Application.Tests.Cookies;

public class CookiePartyClassifierTests
{
    [Theory]
    [InlineData("example.com", "example.com", CookiePartyType.FirstParty)]
    [InlineData("EXAMPLE.COM", "example.com", CookiePartyType.FirstParty)]
    [InlineData("other.com", "example.com", CookiePartyType.ThirdParty)]
    [InlineData(null, "example.com", CookiePartyType.Unknown)]
    [InlineData("example.com", null, CookiePartyType.Unknown)]
    public void UsesRegistrableDomains_WithoutChangingConsentOrMakingPurposeAssumptions(
        string? cookieDomain, string? pageDomain, CookiePartyType expected)
    {
        var resolver = new Mock<IRegistrableDomainResolver>();
        resolver.Setup(x => x.GetRegistrableDomain("cookie.example")).Returns(cookieDomain);
        resolver.Setup(x => x.GetRegistrableDomain("final.example")).Returns(pageDomain);
        var classifier = new CookiePartyClassifier(new DomainPartyClassifier(resolver.Object));
        Assert.Equal(expected, classifier.Classify("cookie.example", "https://final.example/after-redirect"));
    }
}
