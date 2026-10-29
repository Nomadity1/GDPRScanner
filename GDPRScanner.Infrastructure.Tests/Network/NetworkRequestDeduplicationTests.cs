using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Network;
using GDPRScanner.Infrastructure.Scanning.Network;

using Microsoft.Playwright;

using Moq;

namespace GDPRScanner.Infrastructure.Tests.Network;

public class NetworkRequestDeduplicationTests
{
    private const string Url = "https://cdn.example.com/asset?v=1";
    private const string FinalUrl = "https://www.example.com/";

    private static IRequest Request(string url = Url, string resourceType = "fetch")
    {
        var request = new Mock<IRequest>(MockBehavior.Strict);
        request.SetupGet(value => value.Url).Returns(url);
        request.SetupGet(value => value.ResourceType).Returns(resourceType);
        return request.Object;
    }

    private static Mock<INetworkPartyClassifier> Classifier()
    {
        var classifier = new Mock<INetworkPartyClassifier>(MockBehavior.Strict);
        classifier.Setup(value => value.Classify(It.IsAny<string>(), FinalUrl)).Returns(NetworkPartyType.FirstParty);
        return classifier;
    }

    [Fact]
    public void ConcurrentRepeatedRequests_ProduceOneObservation_WithAccurateCount()
    {
        var classifier = Classifier();
        var observer = new NetworkRequestObserver(classifier.Object, ConsentState.BeforeConsent);
        var request = Request();

        Parallel.For(0, 1000, _ => observer.Observe(request));
        var observation = Assert.Single(observer.GetObservations(FinalUrl));

        Assert.Equal(1000, observation.OccurrenceCount);
        Assert.Equal(Url, observation.RequestUrl);
        Assert.Equal("cdn.example.com", observation.Domain);
        Assert.Equal("fetch", observation.ResourceType);
        Assert.Equal(NetworkPartyType.FirstParty, observation.PartyType);
        Assert.Equal(ConsentState.BeforeConsent, observation.ConsentState);
        classifier.Verify(value => value.Classify(Url, FinalUrl), Times.Once);
    }

    [Theory]
    [InlineData("https://cdn.example.com/other?v=1", "fetch")]
    [InlineData("https://cdn.example.com/asset?v=2", "fetch")]
    [InlineData("https://cdn.example.com/asset", "fetch")]
    [InlineData("https://cdn.example.com/Asset?v=1", "fetch")]
    [InlineData("https://other.example.com/asset?v=1", "fetch")]
    [InlineData(Url, "script")]
    public void DifferentUrlsOrResourceTypes_AreNotCombined(string secondUrl, string secondType)
    {
        var observer = new NetworkRequestObserver(Classifier().Object, ConsentState.Rejected);
        observer.Observe(Request());
        observer.Observe(Request());
        observer.Observe(Request(secondUrl, secondType));

        var observations = observer.GetObservations(FinalUrl);

        Assert.Equal(2, observations.Count);
        Assert.Equal(2, Assert.Single(observations, value => value.RequestUrl == Url && value.ResourceType == "fetch").OccurrenceCount);
        Assert.Equal(1, Assert.Single(observations, value => value.RequestUrl == secondUrl && value.ResourceType == secondType).OccurrenceCount);
        Assert.Equal(3, observations.Sum(value => value.OccurrenceCount));
    }

    [Fact]
    public void ConsentMeasurements_KeepIndependentCounts()
    {
        foreach (var state in new[] { ConsentState.BeforeConsent, ConsentState.Rejected, ConsentState.Accepted })
        {
            var observer = new NetworkRequestObserver(Classifier().Object, state);
            observer.Observe(Request());
            observer.Observe(Request());

            var observation = Assert.Single(observer.GetObservations(FinalUrl));

            Assert.Equal(state, observation.ConsentState);
            Assert.Equal(2, observation.OccurrenceCount);
        }
    }

    [Fact]
    public void LaterRequests_DoNotChangeAnAlreadyCapturedSnapshot()
    {
        var observer = new NetworkRequestObserver(Classifier().Object, ConsentState.Accepted);
        observer.Observe(Request());
        var first = Assert.Single(observer.GetObservations(FinalUrl));
        observer.Observe(Request());
        var next = Assert.Single(observer.GetObservations(FinalUrl));

        Assert.Equal(1, first.OccurrenceCount);
        Assert.Equal(2, next.OccurrenceCount);
    }
}
