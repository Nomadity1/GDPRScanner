using GDPRScanner.Domain.Entities.ThirdParties;

namespace GDPRScanner.Application.Abstractions.ThirdParties;

public interface IThirdPartyDomainStore
{
    Task SaveAsync(Guid scanId, IReadOnlyCollection<ThirdPartyDomainObservation> observations,
        CancellationToken cancellationToken = default);

    // Null means no summary has been saved. An empty collection is a saved result
    // with no confirmed third-party domains, which must remain distinguishable.
    Task<IReadOnlyCollection<ThirdPartyDomainObservation>?> GetAsync(Guid scanId,
        CancellationToken cancellationToken = default);
}
