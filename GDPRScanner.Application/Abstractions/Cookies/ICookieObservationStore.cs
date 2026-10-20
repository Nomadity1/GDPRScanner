using GDPRScanner.Domain.Entities.Cookies;

namespace GDPRScanner.Application.Abstractions.Cookies;

public interface ICookieObservationStore
{
    Task SaveAsync(
        Guid scanId,
        IReadOnlyCollection<CookieObservation> observations,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<CookieObservation>> GetAsync(
        Guid scanId,
        CancellationToken cancellationToken = default);
}