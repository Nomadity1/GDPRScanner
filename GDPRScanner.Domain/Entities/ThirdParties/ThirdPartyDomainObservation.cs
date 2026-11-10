using GDPRScanner.Domain.Enums.Consent;

namespace GDPRScanner.Domain.Entities.ThirdParties;

/// <summary>
/// Summarizes an observed third-party hostname in one consent scenario.
/// The application supplies counts and any explicitly identified service.
/// </summary>
public sealed class ThirdPartyDomainObservation
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Domain { get; private set; }
    public ConsentState ConsentState { get; private set; }

    // Number of cookie/network observation records contributing to this summary.
    public int ObservationCount { get; private set; }

    // Total network requests, including repeats already counted by US16.
    // Cookies contribute observations but never increase RequestCount.
    public int RequestCount { get; private set; }

    // Unknown services stay null. Names/categories come from the same service
    // definition, so the summary cannot accidentally store contradictory metadata.
    public KnownService? KnownService { get; private set; }
    public string? ServiceName => KnownService?.Name;
    public string? ServiceCategory => KnownService?.Category;

    public ThirdPartyDomainObservation(
        string domain,
        ConsentState consentState,
        int observationCount,
        int requestCount,
        KnownService? knownService = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(observationCount);
        ArgumentOutOfRangeException.ThrowIfNegative(requestCount);
        Domain = domain;
        ConsentState = consentState;
        ObservationCount = observationCount;
        RequestCount = requestCount;
        KnownService = knownService;
    }
}
