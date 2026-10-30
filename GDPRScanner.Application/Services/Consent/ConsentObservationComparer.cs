using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;

namespace GDPRScanner.Application.Services.Consent;

internal static class ConsentObservationComparer
{
    public static (
        IReadOnlyCollection<CookieObservation> Added,
        IReadOnlyCollection<CookieObservation> Removed,
        IReadOnlyCollection<CookieObservation> Remaining)
        CompareCookies(
            IReadOnlyCollection<CookieObservation> before,
            IReadOnlyCollection<CookieObservation> after)
    {
        var beforeKeys = before
            .Select(ConsentObservationIdentity.CookieKey)
            .ToHashSet();

        var afterKeys = after
            .Select(ConsentObservationIdentity.CookieKey)
            .ToHashSet();

        var added = after
            .Where(cookie =>
                !beforeKeys.Contains(
                    ConsentObservationIdentity.CookieKey(cookie)))
            .ToArray();

        var removed = before
            .Where(cookie =>
                !afterKeys.Contains(
                    ConsentObservationIdentity.CookieKey(cookie)))
            .ToArray();

        var remaining = after
            .Where(cookie =>
                beforeKeys.Contains(
                    ConsentObservationIdentity.CookieKey(cookie)))
            .ToArray();

        return (added, removed, remaining);
    }

    public static (
        IReadOnlyCollection<NetworkRequestObservation> Added,
        IReadOnlyCollection<NetworkRequestObservation> Removed,
        IReadOnlyCollection<NetworkRequestObservation> Remaining)
        CompareRequests(
            IReadOnlyCollection<NetworkRequestObservation> before,
            IReadOnlyCollection<NetworkRequestObservation> after)
    {
        var beforeKeys = before
            .Select(ConsentObservationIdentity.RequestKey)
            .ToHashSet();

        var afterKeys = after
            .Select(ConsentObservationIdentity.RequestKey)
            .ToHashSet();

        var added = after
            .Where(request =>
                !beforeKeys.Contains(
                    ConsentObservationIdentity.RequestKey(request)))
            .ToArray();

        var removed = before
            .Where(request =>
                !afterKeys.Contains(
                    ConsentObservationIdentity.RequestKey(request)))
            .ToArray();

        var remaining = after
            .Where(request =>
                beforeKeys.Contains(
                    ConsentObservationIdentity.RequestKey(request)))
            .ToArray();

        return (added, removed, remaining);
    }
}
