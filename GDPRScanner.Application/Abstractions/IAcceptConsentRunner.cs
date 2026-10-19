using GDPRScanner.Application.Models;

namespace GDPRScanner.Application.Abstractions
{
    public interface IAcceptConsentRunner
    {
        Task<AcceptScenarioResult> RunAsync(
            Guid scanId,
            string url,
            CancellationToken cancellationToken = default);
    }
}
