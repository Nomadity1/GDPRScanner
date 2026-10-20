using GDPRScanner.Domain.Enums.Consent;
namespace GDPRScanner.Domain.Entities.Network;

public sealed class NetworkRequestObservation
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string RequestUrl { get; private set; }
    public string Domain { get; private set; }
    public string ResourceType { get; private set; }
    public ConsentState ConsentState { get; private set; }
    public NetworkRequestObservation(
        string requestUrl,
        string domain,
        string resourceType,
        ConsentState consentState)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        RequestUrl = requestUrl;
        Domain = domain;
        ResourceType = resourceType;
        ConsentState = consentState;
    }
}
