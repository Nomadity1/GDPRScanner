using GDPRScanner.Domain.Entities.Network;

namespace GDPRScanner.Application.Services.Network;

public sealed record NetworkRequestPurposeAssessment(
    string Kind, string Label, string Reason, string? Path, bool ReviewFirst, string ReasonCode);

public static class NetworkRequestPurposeAssessor
{
    public static NetworkRequestPurposeAssessment Assess(NetworkRequestObservation request)
    {
        if (!Uri.TryCreate(request.RequestUrl, UriKind.Absolute, out var url) ||
            (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
            return Unknown(null);

        // Match the documented endpoint before falling back to the browser's resource type.
        if (IsAnalyticsCollection(url))
            return new("analytics", "Likely analytics",
                "The host and path match a Google Analytics collection endpoint.", url.AbsolutePath, true, "googleAnalyticsCollection");

        if (url.Host == "pagead2.googlesyndication.com" && url.AbsolutePath == "/pagead/js/adsbygoogle.js")
            return new("advertising", "Likely advertising",
                "The host and path match Google’s documented AdSense advertising script.", url.AbsolutePath, true, "googleAdSenseScript");

        if (IsCookiebotScript(url))
            return new("consentManagement", "Loads cookie controls",
                "The host and path match the Cookiebot consent script.", url.AbsolutePath, false, "cookiebotScript");

        return request.ResourceType switch
        {
            "image" => PageResource("image", url.AbsolutePath),
            "font" => PageResource("font", url.AbsolutePath),
            "stylesheet" => PageResource("stylesheet", url.AbsolutePath),
            _ => Unknown(url.AbsolutePath)
        };
    }

    internal static bool IsAnalyticsCollection(Uri url) =>
        ((url.Host == "google-analytics.com" || url.Host.EndsWith(".google-analytics.com", StringComparison.Ordinal)) &&
            url.AbsolutePath is "/collect" or "/g/collect") ||
        (url.Host == "analytics.google.com" && url.AbsolutePath == "/g/collect");

    internal static bool IsCookiebotScript(Uri url) =>
        url.Host == "consent.cookiebot.com" && url.AbsolutePath == "/uc.js";

    private static NetworkRequestPurposeAssessment PageResource(string resource, string path) =>
        new("pageResource", "Loads a page resource",
            $"The browser reported this request as a page resource ({resource}).", path, false, resource);

    private static NetworkRequestPurposeAssessment Unknown(string? path) =>
        new("unknown", "Purpose unknown · Manual review",
            "The captured request does not provide enough evidence to identify its purpose.", path, false, "insufficientEvidence");
}
