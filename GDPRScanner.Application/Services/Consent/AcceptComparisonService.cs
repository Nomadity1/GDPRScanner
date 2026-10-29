using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;

namespace GDPRScanner.Application.Services.Consent;
// Compares cookies and request identities before consent and during the Accept scenario
// Returns added, removed and remaining observations only for a completed Accept measurement
// Cookies use name, normalized domain and path; requests use their full URL and resource type
// Request differences describe observation windows, not proof that traffic was blocked
// Does not assess whether the observations indicate a compliance issue
public sealed class AcceptComparisonService
{
    // Compares cookies before and after Accept
    public AcceptComparisonResult? Compare(
        IReadOnlyCollection<CookieObservation> beforeCookies,
        IReadOnlyCollection<NetworkRequestObservation> beforeRequests,
        AcceptScanResult acceptResult)
    {
        ArgumentNullException.ThrowIfNull(beforeCookies);
        ArgumentNullException.ThrowIfNull(beforeRequests);
        ArgumentNullException.ThrowIfNull(acceptResult);

        // Missing button or failed attempt may contain empty lists
        // Comparing those lists would incorrectly suggest that cookies disappeared
        if (acceptResult.Status != AcceptScenarioStatus.Completed)
        {
            return null;
        }
        
        // Build sets of cookie identities for efficient search
        // Observation IDs are not used: the same cookie can have a new ID
        // when it is observed again after Accept
        var beforeKeys = beforeCookies
            .Select(CookieKey)
            .ToHashSet();
        
        var acceptedKeys = acceptResult.Cookies
            .Select(CookieKey)
            .ToHashSet();

        // Request comparisons measure presence, not how many times a URL was requested
        var beforeRequestKeys = beforeRequests.Select(RequestKey).ToHashSet();
        var acceptedRequestKeys = acceptResult.NetworkRequests.Select(RequestKey).ToHashSet();

        return new AcceptComparisonResult
        {
            // Present after Accept, but absent from the initial measurement
            AddedCookies = acceptResult.Cookies
                .Where(cookie => !beforeKeys.Contains(CookieKey(cookie)))
                .ToArray(),

            // Present initially, but absent from the after-Accept snapshot
            RemovedCookies = beforeCookies
                .Where(cookie => !acceptedKeys.Contains(CookieKey(cookie)))
                .ToArray(),

            // Present in both snapshots
            // Return the after-Accept observation as the supporting evidence
            // Other properties, such as expiry or Secure, may still have changed
            RemainingCookies = acceptResult.Cookies
                .Where(cookie => beforeKeys.Contains(CookieKey(cookie)))
                .ToArray(),

            AddedRequests = acceptResult.NetworkRequests
                .Where(request => !beforeRequestKeys.Contains(RequestKey(request)))
                .DistinctBy(RequestKey)
                .ToArray(),

            // Not observed after Accept does not prove a request was blocked or undone.
            RemovedRequests = beforeRequests
                .Where(request => !acceptedRequestKeys.Contains(RequestKey(request)))
                .DistinctBy(RequestKey)
                .ToArray(),

            // Keep the Accept observation as evidence for identities seen in both windows.
            RemainingRequests = acceptResult.NetworkRequests
                .Where(request => beforeRequestKeys.Contains(RequestKey(request)))
                .DistinctBy(RequestKey)
                .ToArray()
        };
    }

    // Creates a comparison key from the cookie's name, domain and path
    // Normalizes domain casing and leading dot + preserves case sensitivity
    private static (string Name, string Domain, string Path) CookieKey(
        CookieObservation cookie)
    {
        return (
            cookie.Name,
            cookie.Domain.TrimStart('.').ToLowerInvariant(),
            cookie.Path);
    }

    // Identifies request by full URL and resource type
    // Query parameters are preserved because they may change request meaning
    private static (string Url, string ResourceType) RequestKey(
        NetworkRequestObservation request)
    {
        return (request.RequestUrl, request.ResourceType);
    }
}
