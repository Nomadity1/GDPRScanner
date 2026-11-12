using GDPRScanner.Application.Services.ThirdParties;

namespace GDPRScanner.Application.Tests.ThirdParties;

public class KnownThirdPartyServiceRegistryTests
{
    [Theory]
    [InlineData("google-analytics.com", "Google Analytics", "Analytics")]
    [InlineData("www.google-analytics.com", "Google Analytics", "Analytics")]
    [InlineData("region1.google-analytics.com", "Google Analytics", "Analytics")]
    [InlineData(".GOOGLE-ANALYTICS.COM.", "Google Analytics", "Analytics")]
    [InlineData("youtube.com", "YouTube", "Video")]
    [InlineData("www.youtube.com", "YouTube", "Video")]
    [InlineData("youtube-nocookie.com", "YouTube", "Video")]
    [InlineData("www.youtube-nocookie.com", "YouTube", "Video")]
    [InlineData("vimeo.com", "Vimeo", "Video")]
    [InlineData("player.vimeo.com", "Vimeo", "Video")]
    public void DocumentedDomainOrSubdomain_IdentifiesService(string hostname, string name, string category)
    {
        var service = new KnownThirdPartyServiceRegistry().Find(hostname);
        Assert.NotNull(service);
        Assert.Equal(name, service.Name);
        Assert.Equal(category, service.Category);
    }

    [Theory]
    [InlineData("notgoogle-analytics.com")]
    [InlineData("google-analytics.com.example.org")]
    [InlineData("notyoutube.com")]
    [InlineData("youtube.com.example.org")]
    [InlineData("youtube-nocookie.com.example.org")]
    [InlineData("playervimeo.com")]
    [InlineData("vimeo.com.example.org")]
    [InlineData("google.com")]
    [InlineData("googletagmanager.com")]
    [InlineData("unknown-provider.example")]
    public void UnknownOrLookalikeDomain_DoesNotInventAService(string hostname)
    {
        Assert.Null(new KnownThirdPartyServiceRegistry().Find(hostname));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("https://www.youtube.com")]
    [InlineData("youtube.com:443")]
    [InlineData("youtube.com/path")]
    [InlineData("youtube.com@example.org")]
    public void InvalidHostname_IsNotMatched(string? hostname)
    {
        Assert.Null(new KnownThirdPartyServiceRegistry().Find(hostname));
    }

    [Fact]
    public void MultipleYouTubeDomains_ResolveToTheSameServiceDefinition()
    {
        var registry = new KnownThirdPartyServiceRegistry();
        var standard = registry.Find("www.youtube.com");
        var privacyEnhanced = registry.Find("www.youtube-nocookie.com");

        Assert.NotNull(standard);
        Assert.Same(standard, privacyEnhanced);
        Assert.Equal(new[] { "youtube.com", "youtube-nocookie.com" }, standard.Domains);
    }

}
