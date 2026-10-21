using GDPRScanner.Application.Models.Consent;

namespace GDPRScanner.Application.Abstractions.Consent
{
    // Abstraction for storing and retrieving the raw results of an accept consent scenario
    public interface IAcceptResultStore
    {
        Task SaveAsync(
            Guid scanId,
            AcceptScenarioResult result,
            CancellationToken cancellationToken = default);

        Task<AcceptScenarioResult?> GetAsync(
            Guid scanId,
            CancellationToken cancellationToken = default);
    }
}
