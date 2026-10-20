using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Application.Abstractions.Analysis
{
    public interface IFindingStore
    {
        Task SaveAsync(
            Guid scanId,
            IReadOnlyCollection<Finding> findings,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyCollection<Finding>> GetAsync(
            Guid scanId,
            CancellationToken cancellationToken = default);
    }
}
