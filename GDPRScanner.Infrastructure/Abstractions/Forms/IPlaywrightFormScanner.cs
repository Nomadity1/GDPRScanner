
using GDPRScanner.Domain.Entities.Forms;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Abstractions.Forms
{
    public interface IPlaywrightFormScanner
    {
        Task<IReadOnlyList<FormObservation>> ScanPageAsync(
            Guid scanId, 
            IPage page, 
            string pageUrl, 
            CancellationToken token = default);
    }
}
