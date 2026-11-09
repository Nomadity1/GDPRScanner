using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Network;

namespace GDPRScanner.Domain.Entities.Network;

public sealed class NetworkRequestObservation
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string RequestUrl { get; private set; }
    public string Domain { get; private set; }
    public string ResourceType { get; private set; }
    public ConsentState ConsentState { get; private set; }

    // Classification is supplied by the collection flow; the model does not guess from the hostname.
    public NetworkPartyType PartyType { get; private set; }

    // Number of captured requests represented by this observation. An individual request counts as one.
    public int OccurrenceCount { get; private set; }

    public NetworkRequestObservation(
        string requestUrl,
        string domain,
        string resourceType,
        ConsentState consentState,
        NetworkPartyType partyType = NetworkPartyType.Unknown,
        int occurrenceCount = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        // A grouped observation must represent at least one captured request.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(occurrenceCount);
        RequestUrl = requestUrl;
        Domain = domain;
        ResourceType = resourceType;
        ConsentState = consentState;
        // Defaults keep existing collection code valid until classification and deduplication are integrated.
        PartyType = partyType;
        OccurrenceCount = occurrenceCount;
    }
}
