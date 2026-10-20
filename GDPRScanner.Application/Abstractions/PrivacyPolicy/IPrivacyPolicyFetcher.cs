using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Abstractions.PrivacyPolicy;

// Defines how content is retrieved from an identified policy page.
public interface IPrivacyPolicyFetcher
{
    Task<GDPRScanner.Domain.Entities.PrivacyPolicy> FetchAsync(
        Guid observationId,
        string policyUrl,
        CancellationToken cancellationToken = default);
}