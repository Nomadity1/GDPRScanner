using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Abstractions;

// Defines how content is retrieved from an identified policy page.
public interface IPrivacyPolicyFetcher
{
    Task<PrivacyPolicy> FetchAsync(
        Guid observationId,
        string policyUrl,
        CancellationToken cancellationToken = default);
}