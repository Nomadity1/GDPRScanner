using GDPRScanner.Application.Abstractions.ThirdParties;

using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.ThirdParties;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Domain.Enums.Network;

namespace GDPRScanner.Application.Services.ThirdParties;

/// <summary>
/// Summarizes already classified observations without repeating the US15/US16 domain comparison.
/// Each hostname appears once per consent state, even when both cookies and requests reference it.
/// </summary>
public sealed class ThirdPartyDomainAggregator(IKnownThirdPartyServiceRegistry services) : IThirdPartyDomainAggregator
{
    public IReadOnlyCollection<ThirdPartyDomainObservation> Aggregate(
        IEnumerable<CookieObservation> cookies,
        IEnumerable<NetworkRequestObservation> requests)
    {
        ArgumentNullException.ThrowIfNull(cookies);
        ArgumentNullException.ThrowIfNull(requests);

        var domains = new HashSet<(string Domain, ConsentState ConsentState)>();
        foreach (var cookie in cookies)
        {
            if (cookie.PartyType == CookiePartyType.ThirdParty)
                AddDomain(cookie.Domain, cookie.ConsentState);
        }
        foreach (var request in requests)
        {
            if (request.PartyType == NetworkPartyType.ThirdParty)
                AddDomain(request.Domain, request.ConsentState);
        }

        // Keep distinct subdomains: they can identify different external services.
        // Sorting makes summaries predictable regardless of the order requests arrived in.
        return domains.OrderBy(item => item.Domain, StringComparer.Ordinal)
            .ThenBy(item => item.ConsentState)
            .Select(item =>
            {
                // Enrich the confirmed third-party hostname only. A registry match
                // never changes the observed domain, consent state or party classification.
                var service = services.Find(item.Domain);
                return new ThirdPartyDomainObservation(item.Domain, item.ConsentState,
                    service?.Name, service?.Category);
            })
            .ToArray();

        void AddDomain(string domain, ConsentState state)
        {
            var hostname = ThirdPartyHostname.Normalize(domain);
            if (hostname is not null)
                domains.Add((hostname, state));
        }
    }
}
