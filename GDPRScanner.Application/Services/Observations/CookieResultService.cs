using GDPRScanner.Application.Abstractions.Observations;
using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Services.Observations;

public sealed class CookieResultService(
    ICookieObservationStore store)
{
    public Task<IReadOnlyCollection<CookieObservation>> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default)
    {
        return store.GetAsync(scanId, cancellationToken);
    }
}