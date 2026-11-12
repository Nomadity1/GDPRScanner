using GDPRScanner.Domain.Entities.Forms;

namespace GDPRScanner.Application.Abstractions.Forms
{
    // Defines how the application requests form detection
    public interface IFormScanner
    {
        Task<IReadOnlyList<FormObservation>> ScanFormsAsync(Guid scanId,
        string url, CancellationToken cancellationToken = default);
    }
}
