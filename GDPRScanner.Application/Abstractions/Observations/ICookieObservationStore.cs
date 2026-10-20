using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Abstractions.Observations;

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