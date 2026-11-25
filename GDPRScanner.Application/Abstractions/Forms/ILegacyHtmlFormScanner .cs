using GDPRScanner.Domain.Entities.Forms;

namespace GDPRScanner.Application.Abstractions.Forms
{
    // Defines how the application requests form detection
    public interface ILegacyHtmlFormScanner
    {
        Task<IReadOnlyList<FormObservation>> CreateFormObservationAsync(
            Guid scanId,
            string pageUrl,
            string renderedHtml,
            CancellationToken cancellationToken = default);
    }
}
