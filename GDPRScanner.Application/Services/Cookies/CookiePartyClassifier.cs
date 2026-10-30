using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Domains;
using GDPRScanner.Domain.Enums.Cookies;

namespace GDPRScanner.Application.Services.Cookies;

// Classify domain relationships only; this does not identify tracking or assess compliance.
public sealed class CookiePartyClassifier(IRegistrableDomainResolver domains) : ICookiePartyClassifier
{
    public CookiePartyType Classify(string? cookieDomain, string? finalPageUrl)
    {
        // If either domain is null or empty, the relationship cannot be determined.
        if (string.IsNullOrEmpty(cookieDomain) || string.IsNullOrEmpty(finalPageUrl))
            return CookiePartyType.Unknown;
        // If either domain is not a valid absolute URI, the relationship cannot be determined.
        if (!Uri.TryCreate(finalPageUrl, UriKind.Absolute, out var page)
            || page.Scheme is not ("http" or "https") || page.HostNameType != UriHostNameType.Dns)
            return CookiePartyType.Unknown;
        // If either domain is not a valid registrable domain, the relationship cannot be determined.
        var pageDomain = domains.GetRegistrableDomain(page.IdnHost);
        var observedDomain = domains.GetRegistrableDomain(cookieDomain);
        if (pageDomain is null || observedDomain is null)
            return CookiePartyType.Unknown;
        // If the registrable domains match, the cookie is first-party; otherwise, it is third-party.
        return string.Equals(pageDomain, observedDomain, StringComparison.OrdinalIgnoreCase)
            ? CookiePartyType.FirstParty
            : CookiePartyType.ThirdParty;
    }
}
