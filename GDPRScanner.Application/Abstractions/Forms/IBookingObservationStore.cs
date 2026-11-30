using GDPRScanner.Domain.Entities.Forms;

namespace GDPRScanner.Application.Abstractions.Forms;

public interface IBookingObservationStore
{
    Task SaveAsync(Guid scanId, IReadOnlyCollection<BookingObservation> observations, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BookingObservation>> GetAsync(Guid scanId, CancellationToken cancellationToken = default);
}
