using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;

namespace GDPRScanner.Application.Services.Consent;

// Library helper to generate unique keys used to identify and compare
// observed cookies and network requests across different consent interactions
internal static class ConsentObservationIdentity
{
    public static (string Name, string Domain, string Path)
        CookieKey(CookieObservation cookie)
    {
        return (
            cookie.Name,
            cookie.Domain.TrimStart('.').ToLowerInvariant(),
            cookie.Path
        );
    }

    public static (string RequestUrl, string ResourceType)
        RequestKey(NetworkRequestObservation request)
    {
        return (
            request.RequestUrl,
            request.ResourceType
        );
    }
}