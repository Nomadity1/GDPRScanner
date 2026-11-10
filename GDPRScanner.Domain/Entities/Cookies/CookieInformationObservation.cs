using GDPRScanner.Domain.Enums.Cookies;

namespace GDPRScanner.Domain.Entities.Cookies;

// Describes the search for cookie information on a scanned page.
public sealed class CookieInformationObservation
{
    public CookieInformationDetectionStatus DetectionStatus { get; }
    public string SourcePageUrl { get; }
    public string? InformationUrl { get; }
    public string? MatchedLinkText { get; }

    private CookieInformationObservation(
        CookieInformationDetectionStatus detectionStatus,
        string sourcePageUrl,
        string? informationUrl = null,
        string? matchedLinkText = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePageUrl);

        DetectionStatus = detectionStatus;
        SourcePageUrl = sourcePageUrl;
        InformationUrl = informationUrl;
        MatchedLinkText = matchedLinkText;
    }

    public static CookieInformationObservation Found(
        string sourcePageUrl, string informationUrl, string? matchedLinkText = null)
    {
        // A found result must point to a web address the user can open.
        if (!Uri.TryCreate(informationUrl, UriKind.Absolute, out var url) ||
            (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("An absolute HTTP or HTTPS URL is required.", nameof(informationUrl));
        }

        return new CookieInformationObservation(
            CookieInformationDetectionStatus.Found, sourcePageUrl, informationUrl, matchedLinkText);
    }

    public static CookieInformationObservation NotDetected(string sourcePageUrl) =>
        new(CookieInformationDetectionStatus.NotDetected, sourcePageUrl);

    public static CookieInformationObservation CouldNotCheck(string sourcePageUrl) =>
        new(CookieInformationDetectionStatus.CouldNotCheck, sourcePageUrl);
}
