using GDPRScanner.Application.Abstractions;
using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Services;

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