using GDPRScanner.Domain.Enums.Consent;

namespace GDPRScanner.Domain.Entities.ThirdParties;

/// <summary>
/// Summarizes an observed third-party hostname in one consent scenario.
/// The application supplies any known-service information from an explicit registry.
/// </summary>
public sealed class ThirdPartyDomainObservation
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Domain { get; private set; }

    // Keep observations from different scenarios separate when domains are summarized.
    public ConsentState ConsentState { get; private set; }

    // Null means the service is not identified. Never infer a service or category
    // merely because the domain was classified as third-party.
    public string? ServiceName { get; private set; }
    public string? ServiceCategory { get; private set; }

    public ThirdPartyDomainObservation(
        string domain,
        ConsentState consentState,
        string? serviceName = null,
        string? serviceCategory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        Domain = domain;
        ConsentState = consentState;
        ServiceName = serviceName;
        ServiceCategory = serviceCategory;
    }
}
