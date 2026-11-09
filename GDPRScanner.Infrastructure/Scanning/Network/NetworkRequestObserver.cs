using GDPRScanner.Application.Abstractions.Network;

using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;

using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Network;

// One observer belongs to one consent measurement. It never combines requests from different scenarios.
internal sealed class NetworkRequestObserver(INetworkPartyClassifier classifier, ConsentState consentState)
{
    private sealed record CapturedRequest(string Url, string Domain, string ResourceType, int Count);
    // Exact URL (including path/query) and resource type define identity, matching consent comparisons.
    // Each observer already belongs to one consent state, so states cannot be merged here.
    private readonly Dictionary<(string Url, string ResourceType), CapturedRequest> _requests = [];
    private readonly object _gate = new();

    public void Observe(IRequest request)
    {
        // URLs without a host (for example data: URLs) cannot be represented by the existing domain model.
        if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
            return;

        var key = (request.Url, request.ResourceType);
        lock (_gate)
        {
            // Count repeats as they arrive instead of keeping an ever-growing list of identical requests.
            _requests[key] = _requests.TryGetValue(key, out var existing)
                ? existing with { Count = checked(existing.Count + 1) }
                : new CapturedRequest(request.Url, uri.Host, request.ResourceType, 1);
        }
    }

    public IReadOnlyCollection<NetworkRequestObservation> GetObservations(string? finalPageUrl)
    {
        CapturedRequest[] snapshot;
        lock (_gate)
            snapshot = _requests.Values.ToArray();

        // The final main-page URL is known only after navigation/the observation window.
        // Classify the captured snapshot now, never against the request's own frame or an earlier redirect hop.
        // Immutable captured records make the snapshot stable even if more requests arrive during classification.
        return snapshot.Select(request => new NetworkRequestObservation(
            request.Url, request.Domain, request.ResourceType, consentState,
            classifier.Classify(request.Url, finalPageUrl), request.Count)).ToArray();
    }
}
