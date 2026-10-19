using GDPRScanner.Application.Models;

namespace GDPRScanner.Application.Abstractions
{

    // Abstraction for storing and retrieving the results of consent comparison scenarios
    public interface IConsentComparisonStore
    {
        Task SaveAsync(
            Guid scanId,
            AcceptScenarioResult result,
            CancellationToken cancellationToken = default);

        Task<AcceptScenarioResult?> GetAcceptResultAsync(
            Guid scanId,
            CancellationToken cancellationToken = default);
    }
}
