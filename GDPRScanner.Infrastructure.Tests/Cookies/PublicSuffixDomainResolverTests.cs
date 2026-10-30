using GDPRScanner.Infrastructure.Domains;

namespace GDPRScanner.Infrastructure.Tests.Cookies;

public class PublicSuffixDomainResolverTests
{
    private readonly PublicSuffixDomainResolver _domains = new();

    [Theory]
    [InlineData("www.example.com", "example.com")]
    [InlineData(".example.com", "example.com")]
    [InlineData("  .EXAMPLE.COM  ", "example.com")]
    [InlineData("shop.example.com.", "example.com")]
    [InlineData("shop.example.co.uk", "example.co.uk")]
    [InlineData("alice.github.io", "alice.github.io")]
    [InlineData("www.alice.github.io", "alice.github.io")]
    [InlineData("a.b.ck", "a.b.ck")]
    [InlineData("sub.www.ck", "www.ck")]
    [InlineData("sub.city.kawasaki.jp", "city.kawasaki.jp")]
    [InlineData("www.bücher.de", "xn--bcher-kva.de")]
    [InlineData("www.xn--bcher-kva.de", "xn--bcher-kva.de")]
    [InlineData("www.食狮.公司.cn", "xn--85x722f.xn--55qx5d.cn")]
    public void ResolvesDomainBoundaries_UsingEmbeddedIcannAndPrivateRules(string host, string expected)
    {
        Assert.Equal(expected, _domains.GetRegistrableDomain(host));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("com")]
    [InlineData("co.uk")]
    [InlineData(".github.io")]
    [InlineData("b.ck")]
    [InlineData("foo.kawasaki.jp")]
    [InlineData("example.invalid")]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("8.8.8.8")]
    [InlineData("[::1]")]
    [InlineData("::1")]
    [InlineData("example..com")]
    [InlineData("example .com")]
    [InlineData("bad_name.example.com")]
    [InlineData("https://example.com")]
    [InlineData("example.com:443")]
    [InlineData("example.com/path")]
    [InlineData("user@example.com")]
    [InlineData("*.example.com")]
    [InlineData("example.com?session=1")]
    public void MissingInvalidOrNonRegistrableDomain_ReturnsNull(string? host)
    {
        Assert.Null(_domains.GetRegistrableDomain(host));
    }

    [Fact]
    public void SharedResolver_SupportsConcurrentReadOnlyLookups()
    {
        Parallel.For(0, 100, _ =>
            Assert.Equal("example.co.uk", _domains.GetRegistrableDomain("shop.example.co.uk")));
    }
}
