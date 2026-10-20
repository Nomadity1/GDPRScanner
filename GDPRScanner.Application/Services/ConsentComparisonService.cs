using GDPRScanner.Application.Models;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Domain.Enums;

namespace GDPRScanner.Application.Services;

// Compares Before consent, Reject and Accept observations
// Cookie identity: name + normalized domain + path
// Network identity: full request URL + resource type
// Differences describe the observations collected during the scenarios
// They do not prove that a request was blocked
public sealed class ConsentComparisonService
{
    public ConsentComparisonResult Compare(
        IReadOnlyCollection<CookieObservation> beforeCookies,
        IReadOnlyCollection<NetworkRequestObservation> beforeRequests,
        RejectScanResult? rejectResult,
        AcceptScenarioResult acceptResult)
    {
        ArgumentNullException.ThrowIfNull(beforeCookies);
        ArgumentNullException.ThrowIfNull(beforeRequests);
        ArgumentNullException.ThrowIfNull(acceptResult);

        var rejectedCookies = rejectResult?.Cookies
            ?? Array.Empty<CookieObservation>();

        var acceptedCookies = acceptResult.Cookies;
        var acceptedRequests = acceptResult.NetworkRequests;

        // Reject data can only be used as a completed measurement
        var rejectCompleted =
            rejectResult?.Status == RejectScenarioStatus.Completed;

        var rejectedRequests = rejectCompleted
            ? rejectResult!.NetworkRequests
            : Array.Empty<NetworkRequestObservation>();

        var beforeCookieKeys = beforeCookies
            .Select(CookieKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var rejectedCookieKeys = rejectedCookies
            .Select(CookieKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var acceptedCookieKeys = acceptedCookies
            .Select(CookieKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var beforeRequestKeys = beforeRequests
            .Select(RequestKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var rejectedRequestKeys = rejectedRequests
            .Select(RequestKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var acceptedRequestKeys = acceptedRequests
            .Select(RequestKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return new ConsentComparisonResult
        {
            BeforeConsentCookieCount = beforeCookies.Count,
            RejectedCookieCount = rejectedCookies.Count,
            AcceptedCookieCount = acceptedCookies.Count,

            AcceptClicked = acceptResult.AcceptClicked,
            AcceptErrorMessage = acceptResult.ErrorMessage,

            // Compare the final Accept cookie snapshot with Before consent
            CookiesAddedAfterAccept = acceptedCookieKeys
                .Except(beforeCookieKeys)
                .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
                .ToArray(),

            CookiesRemovedAfterAccept = beforeCookieKeys
                .Except(acceptedCookieKeys)
                .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
                .ToArray(),

            CookiesUnchangedAfterAccept = acceptedCookieKeys
                .Intersect(beforeCookieKeys)
                .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
                .ToArray(),

            // Only compare requests with Reject when Reject completed
            // Otherwise, do not report misleading request differences
            RequestsAddedAfterAccept = rejectCompleted
                ? acceptedRequestKeys
                    .Except(rejectedRequestKeys)
                    .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
                    .ToArray()
                : Array.Empty<string>(),

            RequestsRemovedAfterAccept = rejectCompleted
                ? rejectedRequestKeys
                    .Except(acceptedRequestKeys)
                    .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
                    .ToArray()
                : Array.Empty<string>()
        };
    }

    private static string CookieKey(CookieObservation cookie)
    {
        var normalizedDomain =
            (cookie.Domain ?? string.Empty)
            .TrimStart('.')
            .ToLowerInvariant();

        return $"{cookie.Name}|{normalizedDomain}|{cookie.Path}";
    }

    private static string CookieKey(AcceptedCookieSnapshot cookie)
    {
        var normalizedDomain =
            (cookie.Domain ?? string.Empty)
            .TrimStart('.')
            .ToLowerInvariant();

        return $"{cookie.Name}|{normalizedDomain}|{cookie.Path}";
    }

    private static string RequestKey(NetworkRequestObservation request)
    {
        return $"{request.RequestUrl}|{request.ResourceType}";
    }

    private static string RequestKey(AcceptedNetworkSnapshot request)
    {
        return $"{request.Url}|{request.ResourceType}";
    }
}