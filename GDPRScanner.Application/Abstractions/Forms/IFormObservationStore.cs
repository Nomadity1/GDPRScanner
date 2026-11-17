using GDPRScanner.Domain.Entities.Forms;

namespace GDPRScanner.Application.Abstractions.Forms
{

    // Abstraction for form observations storage and retrieval
    public interface IFormObservationStore
    {
        Task SaveFormObservationsAsync(
            Guid scanId,
            IReadOnlyCollection<FormObservation> observations,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyCollection<FormObservation>> GetFormObservationsAsync(
            Guid scanId,
            CancellationToken cancellationToken = default);
    }
}
