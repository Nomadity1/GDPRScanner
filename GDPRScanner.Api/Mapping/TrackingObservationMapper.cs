using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Shared.DTOs.Network;

namespace GDPRScanner.Api.Mapping;

internal static class TrackingObservationMapper
{
    // Keep the same observation fields in baseline, scenario and comparison responses.
    public static CookieObservationDto MapCookie(CookieObservation cookie) => MapCookie(cookie, null);

    public static CookieObservationDto[] MapMeasuredCookies(
        IReadOnlyCollection<CookieObservation> cookies,
        IReadOnlyCollection<NetworkRequestObservation> requests,
        ConsentState scenario,
        IReadOnlyCollection<NetworkRequestObservation>? baselineRequests = null)
    {
        var assessments = CookiePurposeAssessor.Assess(cookies, requests, scenario, baselineRequests);
        return cookies.Select(cookie => MapCookie(cookie, assessments[cookie.Id])).ToArray();
    }

    private static CookieObservationDto MapCookie(CookieObservation cookie, CookiePurposeAssessment? assessment) => new()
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
        PartyType = cookie.PartyType.ToString(),
        Assessment = assessment is null ? null : new CookiePurposeAssessmentDto(
            assessment.Purpose, assessment.Kind, assessment.Label, assessment.Reason,
            assessment.CatalogHint is { } hint
                ? new CookieCatalogHintDto(hint.Service, hint.Category, hint.DomainMatched, hint.SourceUrl)
                : null,
            assessment.SourceUrl, assessment.ConsentCategory, assessment.ReasonCode)
    };

    public static NetworkRequestObservationDto MapRequest(NetworkRequestObservation request)
    {
        var assessment = NetworkRequestPurposeAssessor.Assess(request);
        return new NetworkRequestObservationDto
        {
            Id = request.Id,
            RequestUrl = request.RequestUrl,
            Domain = request.Domain,
            ResourceType = request.ResourceType,
            ConsentState = request.ConsentState.ToString(),
            PartyType = request.PartyType.ToString(),
            OccurrenceCount = request.OccurrenceCount,
            Assessment = new NetworkRequestPurposeAssessmentDto(
                assessment.Kind, assessment.Label, assessment.Reason, assessment.Path, assessment.ReviewFirst)
            {
                ReasonCode = assessment.ReasonCode
            }
        };
    }
}
