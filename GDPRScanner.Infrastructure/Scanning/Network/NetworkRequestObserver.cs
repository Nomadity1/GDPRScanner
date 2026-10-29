using GDPRScanner.Application.Abstractions.Network;

using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;

using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Network;

// One observer belongs to one consent measurement. It never combines requests from different scenarios.
internal sealed class NetworkRequestObserver(INetworkPartyClassifier classifier, ConsentState consentState)
{
    private sealed record CapturedRequest(string Url, string Domain, string ResourceType);
    private readonly List<CapturedRequest> _requests = [];
    private readonly object _gate = new();

    public void Observe(IRequest request)
    {
        // URLs without a host (for example data: URLs) cannot be represented by the existing domain model.
        if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
            return;

        lock (_gate)
            _requests.Add(new CapturedRequest(request.Url, uri.Host, request.ResourceType));
    }

    public IReadOnlyCollection<NetworkRequestObservation> GetObservations(string? finalPageUrl)
    {
        CapturedRequest[] snapshot;
        lock (_gate)
            snapshot = _requests.ToArray();

        // The final main-page URL is known only after navigation/the observation window.
        // Classify the captured snapshot now, never against the request's own frame or an earlier redirect hop.
        // Keep repeated requests separate with OccurrenceCount = 1; deduplication is a separate step.
        return snapshot.Select(request => new NetworkRequestObservation(
            request.Url, request.Domain, request.ResourceType, consentState,
            classifier.Classify(request.Url, finalPageUrl))).ToArray();
    }
}
