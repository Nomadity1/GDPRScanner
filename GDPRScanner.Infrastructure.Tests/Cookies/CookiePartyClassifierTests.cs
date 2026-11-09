using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Infrastructure.Domains;

namespace GDPRScanner.Infrastructure.Tests.Cookies;

// Exercise the classifier against the real embedded list, not a hand-written suffix table.
public class CookiePartyClassifierTests
{
    private readonly CookiePartyClassifier _classifier = new(new DomainPartyClassifier(new PublicSuffixDomainResolver()));

    [Theory]
    [InlineData("example.com", "https://example.com/", CookiePartyType.FirstParty)]
    [InlineData(".example.com", "https://www.example.com/", CookiePartyType.FirstParty)]
    [InlineData("cdn.example.com", "https://shop.example.com/", CookiePartyType.FirstParty)]
    [InlineData(".EXAMPLE.COM", "https://WWW.EXAMPLE.COM:8443/path?query=1", CookiePartyType.FirstParty)]
    [InlineData("example.com.", "https://www.example.com./", CookiePartyType.FirstParty)]
    [InlineData("example.com", "http://example.com/", CookiePartyType.FirstParty)]
    [InlineData("example.co.uk", "https://shop.example.co.uk/", CookiePartyType.FirstParty)]
    [InlineData("bücher.de", "https://www.xn--bcher-kva.de/", CookiePartyType.FirstParty)]
    [InlineData("xn--bcher-kva.de", "https://www.bücher.de/", CookiePartyType.FirstParty)]
    [InlineData("sub.www.ck", "https://www.ck/", CookiePartyType.FirstParty)]
    [InlineData("example.org", "https://example.com/", CookiePartyType.ThirdParty)]
    [InlineData("notexample.com", "https://example.com/", CookiePartyType.ThirdParty)]
    [InlineData("example.com.evil.org", "https://example.com/", CookiePartyType.ThirdParty)]
    [InlineData("example.co.uk", "https://other.co.uk/", CookiePartyType.ThirdParty)]
    [InlineData("bob.github.io", "https://alice.github.io/", CookiePartyType.ThirdParty)]
    [InlineData("cdn.alice.github.io", "https://alice.github.io/", CookiePartyType.FirstParty)]
    [InlineData("a.b.ck", "https://c.b.ck/", CookiePartyType.ThirdParty)]
    [InlineData("example.com", "https://final.example.org/redirected", CookiePartyType.ThirdParty)]
    public void ClassifiesCookieDomain_RelativeToFinalPage(string cookieDomain, string finalPageUrl, CookiePartyType expected)
    {
        Assert.Equal(expected, _classifier.Classify(cookieDomain, finalPageUrl));
    }

    [Theory]
    [InlineData(null, "https://example.com")]
    [InlineData("", "https://example.com")]
    [InlineData("co.uk", "https://example.co.uk")]
    [InlineData("github.io", "https://alice.github.io")]
    [InlineData("example.invalid", "https://example.com")]
    [InlineData("https://example.com", "https://example.com")]
    [InlineData("example.com", null)]
    [InlineData("example.com", "not a URL")]
    [InlineData("example.com", "/relative")]
    [InlineData("example.com", "ftp://example.com")]
    [InlineData("example.com", "https://co.uk")]
    [InlineData("example.com", "https://localhost")]
    [InlineData("example.com", "https://example.invalid")]
    [InlineData("127.0.0.1", "https://127.0.0.1")]
    [InlineData("example.com", "https://127.0.0.1")]
    public void InsufficientDomainInformation_ReturnsUnknown(string? cookieDomain, string? finalPageUrl)
    {
        Assert.Equal(CookiePartyType.Unknown, _classifier.Classify(cookieDomain, finalPageUrl));
    }
}
