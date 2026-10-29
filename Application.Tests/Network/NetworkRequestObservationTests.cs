using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Network;

namespace GDPRScanner.Application.Tests.Network;

public class NetworkRequestObservationTests
{
    [Theory]
    [InlineData(ConsentState.BeforeConsent)]
    [InlineData(ConsentState.Rejected)]
    [InlineData(ConsentState.Accepted)]
    public void ExistingCallers_DefaultToUnknownAndOneOccurrence(ConsentState state)
    {
        // A matching-looking hostname alone must not invent a party classification.
        var request = new NetworkRequestObservation("https://example.com/script.js", "example.com", "script", state);

        Assert.Equal(NetworkPartyType.Unknown, request.PartyType);
        Assert.Equal(1, request.OccurrenceCount);
        Assert.Equal(state, request.ConsentState);
    }

    [Theory]
    [InlineData(NetworkPartyType.Unknown, ConsentState.BeforeConsent, "document")]
    [InlineData(NetworkPartyType.FirstParty, ConsentState.Rejected, "script")]
    [InlineData(NetworkPartyType.ThirdParty, ConsentState.Accepted, "fetch")]
    public void GroupedObservation_PreservesClassificationCountAndRequestDetails(
        NetworkPartyType partyType, ConsentState state, string resourceType)
    {
        const string url = "https://cdn.example.com/resource?version=2";
        var request = new NetworkRequestObservation(url, "cdn.example.com", resourceType, state, partyType, 4);

        Assert.Equal(partyType, request.PartyType);
        Assert.Equal(4, request.OccurrenceCount);
        Assert.Equal(url, request.RequestUrl);
        Assert.Equal("cdn.example.com", request.Domain);
        Assert.Equal(resourceType, request.ResourceType);
        Assert.Equal(state, request.ConsentState);
        Assert.NotEqual(Guid.Empty, request.Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Observation_WithoutPositiveOccurrenceCount_IsRejected(int count)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new NetworkRequestObservation("https://example.com/", "example.com", "document",
                ConsentState.BeforeConsent, occurrenceCount: count));

        Assert.Equal("occurrenceCount", error.ParamName);
    }
}
