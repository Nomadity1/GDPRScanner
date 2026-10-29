using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Domains;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Domain.Enums.Domains;

namespace GDPRScanner.Application.Services.Cookies;

// Keep the existing cookie contract while sharing domain-boundary logic with network requests.
public sealed class CookiePartyClassifier(IDomainPartyClassifier domains) : ICookiePartyClassifier
{
    public CookiePartyType Classify(string? cookieDomain, string? finalPageUrl) =>
        domains.Classify(cookieDomain, finalPageUrl) switch
        {
            DomainPartyType.FirstParty => CookiePartyType.FirstParty,
            DomainPartyType.ThirdParty => CookiePartyType.ThirdParty,
            _ => CookiePartyType.Unknown
        };
}
