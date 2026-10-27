using GDPRScanner.Domain.Enums.Cookies;

namespace GDPRScanner.Application.Abstractions.Cookies;

public interface ICookiePartyClassifier
{
    // Use the final main-page URL after redirects, not the request/frame URL that set a cookie.
    CookiePartyType Classify(string? cookieDomain, string? finalPageUrl);
}
