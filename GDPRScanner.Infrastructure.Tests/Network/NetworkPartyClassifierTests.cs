using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Domain.Enums.Network;
using GDPRScanner.Infrastructure.Domains;

namespace GDPRScanner.Infrastructure.Tests.Network;

public class NetworkPartyClassifierTests
{
    private readonly NetworkPartyClassifier _classifier = new(new DomainPartyClassifier(new PublicSuffixDomainResolver()));

    [Theory]
    [InlineData("https://example.com/asset.js", "https://example.com/", NetworkPartyType.FirstParty)]
    [InlineData("https://example.com/asset.js", "https://www.example.com/", NetworkPartyType.FirstParty)]
    [InlineData("https://cdn.example.com/asset.js", "https://shop.example.com/", NetworkPartyType.FirstParty)]
    [InlineData("https://EXAMPLE.COM/asset.js", "https://WWW.EXAMPLE.COM:8443/path?query=1", NetworkPartyType.FirstParty)]
    [InlineData("https://example.com./asset.js", "https://www.example.com./", NetworkPartyType.FirstParty)]
    [InlineData("https://example.com/asset.js", "http://example.com/", NetworkPartyType.FirstParty)]
    [InlineData("https://example.co.uk/asset.js", "https://shop.example.co.uk/", NetworkPartyType.FirstParty)]
    [InlineData("https://bücher.de/asset.js", "https://www.xn--bcher-kva.de/", NetworkPartyType.FirstParty)]
    [InlineData("https://xn--bcher-kva.de/asset.js", "https://www.bücher.de/", NetworkPartyType.FirstParty)]
    [InlineData("https://sub.www.ck/asset.js", "https://www.ck/", NetworkPartyType.FirstParty)]
    [InlineData("https://example.org/asset.js", "https://example.com/", NetworkPartyType.ThirdParty)]
    [InlineData("https://notexample.com/asset.js", "https://example.com/", NetworkPartyType.ThirdParty)]
    [InlineData("https://example.com.evil.org/asset.js", "https://example.com/", NetworkPartyType.ThirdParty)]
    [InlineData("https://example.co.uk/asset.js", "https://other.co.uk/", NetworkPartyType.ThirdParty)]
    [InlineData("https://bob.github.io/asset.js", "https://alice.github.io/", NetworkPartyType.ThirdParty)]
    [InlineData("https://cdn.alice.github.io/asset.js", "https://alice.github.io/", NetworkPartyType.FirstParty)]
    [InlineData("https://a.b.ck/asset.js", "https://c.b.ck/", NetworkPartyType.ThirdParty)]
    [InlineData("https://example.com/asset.js", "https://final.example.org/redirected", NetworkPartyType.ThirdParty)]
    public void ClassifiesRequestUrl_RelativeToFinalPage(string requestUrl, string finalPageUrl, NetworkPartyType expected)
    {
        Assert.Equal(expected, _classifier.Classify(requestUrl, finalPageUrl));
    }


    [Theory]
    [InlineData(null, "https://example.com/")]
    [InlineData("", "https://example.com/")]
    [InlineData("/asset.js", "https://example.com/")]
    [InlineData("not a URL", "https://example.com/")]
    [InlineData("data:text/plain,hello", "https://example.com/")]
    [InlineData("ftp://example.com/file", "https://example.com/")]
    [InlineData("https://127.0.0.1/", "https://example.com/")]
    [InlineData("https://[::1]/", "https://example.com/")]
    [InlineData("https://co.uk/", "https://example.com/")]
    [InlineData("https://example.invalid/", "https://example.com/")]
    [InlineData("https://example.com/", null)]
    [InlineData("https://example.com/", "not a URL")]
    [InlineData("https://example.com/", "https://localhost/")]
    [InlineData("https://example.com/", "https://127.0.0.1/")]
    public void InsufficientDomainInformation_ReturnsUnknown(string? requestUrl, string? finalPageUrl)
    {
        Assert.Equal(NetworkPartyType.Unknown, _classifier.Classify(requestUrl, finalPageUrl));
    }

    [Fact]
    public void RequestPortPathAndQuery_DoNotChangeTheDomainRelationship()
    {
        Assert.Equal(NetworkPartyType.FirstParty,
            _classifier.Classify("https://cdn.example.com:8443/path?next=other.org", "https://www.example.com/"));
    }
}
