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

        var domains = new Dictionary<(string Domain, ConsentState ConsentState), (int Observations, int Requests)>();
        foreach (var cookie in cookies)
        {
            if (cookie.PartyType == CookiePartyType.ThirdParty)
                AddDomain(cookie.Domain, cookie.ConsentState, requestCount: 0);
        }
        foreach (var request in requests)
        {
            if (request.PartyType == NetworkPartyType.ThirdParty)
                AddDomain(request.Domain, request.ConsentState, request.OccurrenceCount);
        }

        // Keep distinct subdomains: they can identify different external services.
        // Sorting makes summaries predictable regardless of the order requests arrived in.
        return domains.OrderBy(item => item.Key.Domain, StringComparer.Ordinal)
            .ThenBy(item => item.Key.ConsentState)
            .Select(item =>
            {
                // Enrich the confirmed third-party hostname only. A registry match
                // never changes the observed domain, consent state or party classification.
                var service = services.Find(item.Key.Domain);
                return new ThirdPartyDomainObservation(item.Key.Domain, item.Key.ConsentState,
                    item.Value.Observations, item.Value.Requests, service);
            })
            .ToArray();

        void AddDomain(string domain, ConsentState state, int requestCount)
        {
            var hostname = ThirdPartyHostname.Normalize(domain);
            if (hostname is null)
                return;

            var key = (hostname, state);
            domains.TryGetValue(key, out var previous);
            // Count each input observation once, but preserve every request occurrence
            // represented by a grouped network observation. Never wrap overflowing counts.
            domains[key] = (checked(previous.Observations + 1), checked(previous.Requests + requestCount));
        }
    }
}
