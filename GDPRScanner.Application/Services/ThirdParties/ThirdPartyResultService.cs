using GDPRScanner.Application.Abstractions.ThirdParties;

using GDPRScanner.Domain.Entities.ThirdParties;

namespace GDPRScanner.Application.Services.ThirdParties;

// Read the saved summary without running the scanner or remapping services.
public sealed class ThirdPartyResultService(IThirdPartyDomainStore store)
{
    public Task<IReadOnlyCollection<ThirdPartyDomainObservation>?> GetAsync(
        Guid scanId, CancellationToken cancellationToken = default) =>
        store.GetAsync(scanId, cancellationToken);
}
