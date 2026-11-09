using GDPRScanner.Application.Abstractions.Domains;
using GDPRScanner.Domain.Enums.Domains;

namespace GDPRScanner.Application.Services.Domains;

// Classify domain relationships only; this does not identify tracking or assess compliance.
public sealed class DomainPartyClassifier(IRegistrableDomainResolver domains) : IDomainPartyClassifier
{
    public DomainPartyType Classify(string? observedHostname, string? finalPageUrl)
    {
        // If either domain is null or empty, the relationship cannot be determined.
        if (string.IsNullOrEmpty(observedHostname) || string.IsNullOrEmpty(finalPageUrl))
            return DomainPartyType.Unknown;
        // The site reference must be a final HTTP(S) page with a DNS hostname.
        if (!Uri.TryCreate(finalPageUrl, UriKind.Absolute, out var page)
            || page.Scheme is not ("http" or "https") || page.HostNameType != UriHostNameType.Dns)
            return DomainPartyType.Unknown;
        // If either domain is not a valid registrable domain, the relationship cannot be determined.
        var pageDomain = domains.GetRegistrableDomain(page.IdnHost);
        var observedDomain = domains.GetRegistrableDomain(observedHostname);
        if (pageDomain is null || observedDomain is null)
            return DomainPartyType.Unknown;
        // Compare registrable domains so subdomains share a site, while separate private-suffix tenants do not.
        return string.Equals(pageDomain, observedDomain, StringComparison.OrdinalIgnoreCase)
            ? DomainPartyType.FirstParty
            : DomainPartyType.ThirdParty;
    }
}
