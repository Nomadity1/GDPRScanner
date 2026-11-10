using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.ThirdParties;

namespace GDPRScanner.Application.Abstractions.ThirdParties;

public interface IThirdPartyDomainAggregator
{
    IReadOnlyCollection<ThirdPartyDomainObservation> Aggregate(
        IEnumerable<CookieObservation> cookies,
        IEnumerable<NetworkRequestObservation> requests);
}
