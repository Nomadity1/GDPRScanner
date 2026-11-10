using GDPRScanner.Domain.Entities.ThirdParties;
using GDPRScanner.Domain.Enums.Consent;

namespace GDPRScanner.Application.Tests.ThirdParties;

public class ThirdPartyModelsTests
{
    [Fact]
    public void ServiceDomainDefinitions_CannotBeChangedThroughTheOriginalCollection()
    {
        string[] domains = ["youtube.com", "youtube-nocookie.com"];
        var service = new KnownService("YouTube", "Video", domains);
        domains[0] = "unrelated.example";

        Assert.Contains("youtube.com", service.Domains);
        Assert.DoesNotContain("unrelated.example", service.Domains);
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<string>)service.Domains).Add("unrelated.example"));
    }

    [Fact]
    public void KnownService_RequiresAtLeastOneDomainForMatching()
    {
        Assert.Throws<ArgumentException>(() => new KnownService("Service", "Video", []));
    }

    [Theory]
    [InlineData("", "Video", "vendor.example")]
    [InlineData("Service", " ", "vendor.example")]
    [InlineData("Service", "Video", " ")]
    public void IncompleteServiceDefinitions_AreRejected(string name, string category, string domain)
    {
        Assert.Throws<ArgumentException>(() => new KnownService(name, category, [domain]));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, -1)]
    public void ImpossibleObservationCounts_AreRejected(int observations, int requests)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ThirdPartyDomainObservation(
            "vendor.example", ConsentState.BeforeConsent, observations, requests));
    }
}
