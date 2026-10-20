using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Application.Abstractions.Cookies;

namespace GDPRScanner.Application.Services.Cookies;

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