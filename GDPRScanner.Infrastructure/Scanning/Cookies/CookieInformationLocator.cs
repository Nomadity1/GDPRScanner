using System.Text.RegularExpressions;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Domain.Entities.Cookies;

namespace GDPRScanner.Infrastructure.Scanning.Cookies;

public sealed class CookieInformationLocator
{
    private static readonly string[] InformationPhrases =
    [
        "cookie policy", "cookies policy", "cookie notice", "cookie information",
        "cookies and privacy", "cookies privacy", "use cookies", "use of cookies",
        "cookiepolicy", "kakpolicy", "cookieinformation", "kakinformation",
        "information om kakor", "om kakor", "om cookies", "använder kakor", "använder cookies"
    ];

    private static readonly string[] SettingsPhrases =
    [
        "cookie settings", "cookie preferences", "cookieinställningar", "kakinställningar",
        "inställningar för kakor", "inställningar för cookies"
    ];

    public CookieInformationObservation Locate(
        string sourcePageUrl, IReadOnlyCollection<PrivacyPolicyLinkCandidate> candidates)
    {
        if (!Uri.TryCreate(sourcePageUrl, UriKind.Absolute, out var source) || !IsWebUrl(source))
            return CookieInformationObservation.CouldNotCheck(sourcePageUrl);

        var selected = candidates
            .Select(candidate => new
            {
                LinkText = candidate.LinkText.Trim(),
                Url = ResolveUrl(source, candidate.Href)
            })
            .Where(candidate => candidate.Url is not null)
            .Select(candidate => new
            {
                candidate.LinkText,
                Url = candidate.Url!,
                Score = GetScore(candidate.LinkText, candidate.Url!)
            })
            .Where(candidate => candidate.Score > 0)
            .OrderByDescending(candidate => candidate.Score)
            .FirstOrDefault();

        return selected is null
            ? CookieInformationObservation.NotDetected(sourcePageUrl)
            : CookieInformationObservation.Found(sourcePageUrl, selected.Url.AbsoluteUri,
                string.IsNullOrEmpty(selected.LinkText) ? null : selected.LinkText);
    }

    private static Uri? ResolveUrl(Uri source, string href)
    {
        href = href.Trim();
        // Fragment-only links are often controls that open a dialog on the current page.
        if (href.Length == 0 || href.StartsWith('#'))
            return null;

        return Uri.TryCreate(source, href, out var url) && IsWebUrl(url) && url != source
            ? url
            : null;
    }

    private static int GetScore(string linkText, Uri url)
    {
        var label = Normalize(linkText);
        // Prefer explicit information over settings. Generic link text needs support from the URL.
        if (ContainsPhrase(label, InformationPhrases) ||
            (label.StartsWith("så här använder ", StringComparison.Ordinal) &&
                (label.EndsWith(" kakor", StringComparison.Ordinal) ||
                    label.EndsWith(" cookies", StringComparison.Ordinal))))
            return 4;

        var pathSegments = url.AbsolutePath.Split('/').Select(segment =>
            Normalize(Uri.UnescapeDataString(segment)));

        if (label is "cookies" or "kakor" ||
            pathSegments.Any(segment => segment is "cookies" or "kakor" ||
                InformationPhrases.Contains(segment)))
        {
            return 3;
        }

        return ContainsPhrase(label, SettingsPhrases) || pathSegments.Any(SettingsPhrases.Contains)
            ? 2
            : 0;
    }

    private static bool ContainsPhrase(string label, IEnumerable<string> phrases) =>
        phrases.Any(phrase => $" {label} ".Contains($" {phrase} ", StringComparison.Ordinal));

    private static string Normalize(string text) =>
        Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();

    private static bool IsWebUrl(Uri url) =>
        url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps;
}
