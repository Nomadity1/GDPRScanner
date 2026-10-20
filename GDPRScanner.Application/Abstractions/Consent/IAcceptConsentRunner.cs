using GDPRScanner.Application.Models.Consent;

namespace GDPRScanner.Application.Abstractions.Consent
{
    public interface IAcceptConsentRunner
    {
        Task<AcceptScenarioResult> RunAsync(
            Guid scanId,
            string url,
            CancellationToken cancellationToken = default);
    }
}
