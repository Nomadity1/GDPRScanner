using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Shared.DTOs.Network;

namespace GDPRScanner.Api.Mapping;

internal static class TrackingObservationMapper
{
    // Keep the same observation fields in baseline, scenario and comparison responses.
    public static CookieObservationDto MapCookie(CookieObservation cookie) => new()
    {
        Id = cookie.Id,
        Name = cookie.Name,
        Domain = cookie.Domain,
        Path = cookie.Path,
        Secure = cookie.Secure,
        HttpOnly = cookie.HttpOnly,
        SameSite = cookie.SameSite,
        ExpiresAtUtc = cookie.ExpiresAtUtc,
        ConsentState = cookie.ConsentState.ToString(),
        PartyType = cookie.PartyType.ToString()
    };

    public static NetworkRequestObservationDto MapRequest(NetworkRequestObservation request) => new()
    {
        Id = request.Id,
        RequestUrl = request.RequestUrl,
        Domain = request.Domain,
        ResourceType = request.ResourceType,
        ConsentState = request.ConsentState.ToString(),
        PartyType = request.PartyType.ToString(),
        OccurrenceCount = request.OccurrenceCount
    };
}
