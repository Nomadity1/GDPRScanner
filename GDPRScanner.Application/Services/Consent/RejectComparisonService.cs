using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Application.Models.Consent;

namespace GDPRScanner.Application.Services.Consent;

/// <summary>
/// Compares cookies and request identities before consent and during the Reject scenario.
/// Returns added, removed and remaining observations only for a completed Reject measurement.
/// Cookies use name, normalized domain and path; requests use their full URL and resource type.
/// Request differences describe observation windows, not proof that traffic was blocked.
/// Does not assess whether the observations indicate a compliance issue.
/// </summary>
public sealed class RejectComparisonService
{

    // Compares the initial cookies with those captured after Reject.
    public RejectComparisonResult? Compare(
        IReadOnlyCollection<CookieObservation> beforeCookies,
        IReadOnlyCollection<NetworkRequestObservation> beforeRequests,
        RejectScanResult rejectResult)
    {
        ArgumentNullException.ThrowIfNull(beforeCookies);
        ArgumentNullException.ThrowIfNull(beforeRequests);
        ArgumentNullException.ThrowIfNull(rejectResult);

        // A missing button or failed attempt may also contain empty lists.
        // Comparing those lists would incorrectly suggest that cookies disappeared.
        if (rejectResult.Status != RejectScenarioStatus.Completed)
        {
            return null;
        }

        // Build sets of cookie identities for efficient lookup.
        // Observation IDs are not used: the same cookie can have a new ID
        // when it is observed again after Reject.
        var beforeKeys = beforeCookies
            .Select(CookieKey)
            .ToHashSet();

        var rejectedKeys = rejectResult.Cookies
            .Select(CookieKey)
            .ToHashSet();

        // Request comparisons measure presence, not how many times a URL was requested.
        var beforeRequestKeys = beforeRequests.Select(RequestKey).ToHashSet();
        var rejectedRequestKeys = rejectResult.NetworkRequests.Select(RequestKey).ToHashSet();

        return new RejectComparisonResult
        {
            // Present after Reject, but absent from the initial measurement.
            AddedCookies = rejectResult.Cookies
                .Where(cookie => !beforeKeys.Contains(CookieKey(cookie)))
                .ToArray(),

            // Present initially, but absent from the after-Reject snapshot.
            RemovedCookies = beforeCookies
                .Where(cookie => !rejectedKeys.Contains(CookieKey(cookie)))
                .ToArray(),

            // Present in both snapshots.
            // Return the after-Reject observation as the supporting evidence.
            // Other properties, such as expiry or Secure, may still have changed.
            RemainingCookies = rejectResult.Cookies
                .Where(cookie => beforeKeys.Contains(CookieKey(cookie)))
                .ToArray(),

            AddedRequests = rejectResult.NetworkRequests
                .Where(request => !beforeRequestKeys.Contains(RequestKey(request)))
                .DistinctBy(RequestKey)
                .ToArray(),

            // Not observed after Reject does not prove a request was blocked or undone.
            RemovedRequests = beforeRequests
                .Where(request => !rejectedRequestKeys.Contains(RequestKey(request)))
                .DistinctBy(RequestKey)
                .ToArray(),

            // Keep the Reject observation as evidence for identities seen in both windows.
            RemainingRequests = rejectResult.NetworkRequests
                .Where(request => beforeRequestKeys.Contains(RequestKey(request)))
                .DistinctBy(RequestKey)
                .ToArray()
        };
    }

    // Creates a comparison key from the cookie's name, domain and path.
    // Normalizes domain casing and a leading dot while preserving
    // case sensitivity for the cookie name and path.

    private static (string Name, string Domain, string Path) CookieKey(
        CookieObservation cookie)
    {
        return (
            cookie.Name,
            cookie.Domain.TrimStart('.').ToLowerInvariant(),
            cookie.Path);
    }


    // Identifies a request by its full URL and resource type.
    // Query parameters are preserved because they may change request meaning.

    private static (string Url, string ResourceType) RequestKey(
        NetworkRequestObservation request)
    {
        return (request.RequestUrl, request.ResourceType);
    }
}
