using GDPRScanner.Application.Models.Consent;

namespace GDPRScanner.Application.Services.Consent;

public sealed class ConsentComparisonService
{
    public ConsentComparisonResult Compare(
        IReadOnlyCollection<AcceptedCookieSnapshot> beforeConsent,
        IReadOnlyCollection<AcceptedCookieSnapshot> rejected,
        IReadOnlyCollection<AcceptedCookieSnapshot> accepted,
        IReadOnlyCollection<AcceptedNetworkSnapshot> beforeRequests,
        IReadOnlyCollection<AcceptedNetworkSnapshot> rejectedRequests,
        IReadOnlyCollection<AcceptedNetworkSnapshot> acceptedRequests,
        bool acceptClicked,
        string? acceptErrorMessage = null)
    {
        var beforeCookieKeys = beforeConsent
            .Select(CookieKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var rejectedCookieKeys = rejected
            .Select(CookieKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var acceptedCookieKeys = accepted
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
            BeforeConsentCookieCount = beforeConsent.Count,
            RejectedCookieCount = rejected.Count,
            AcceptedCookieCount = accepted.Count,

            CookiesAddedAfterAccept = acceptedCookieKeys
                .Except(beforeCookieKeys)
                .OrderBy(x => x)
                .ToArray(),

            CookiesRemovedAfterAccept = beforeCookieKeys
                .Except(acceptedCookieKeys)
                .OrderBy(x => x)
                .ToArray(),

            CookiesUnchangedAfterAccept = acceptedCookieKeys
                .Intersect(beforeCookieKeys)
                .OrderBy(x => x)
                .ToArray(),

            RequestsAddedAfterAccept = acceptedRequestKeys
                .Except(rejectedRequestKeys)
                .OrderBy(x => x)
                .ToArray(),

            RequestsRemovedAfterAccept = rejectedRequestKeys
                .Except(acceptedRequestKeys)
                .OrderBy(x => x)
                .ToArray(),

            AcceptClicked = acceptClicked,
            AcceptErrorMessage = acceptErrorMessage
        };
    }

    private static string CookieKey(AcceptedCookieSnapshot cookie) =>
        $"{cookie.Name}|{cookie.Domain}|{cookie.Path}";

    private static string RequestKey(AcceptedNetworkSnapshot request) =>
        $"{request.Method}|{request.Url}|{request.ResourceType}";
}
