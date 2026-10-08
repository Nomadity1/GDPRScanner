using GDPRScanner.Application.Abstractions;
using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Infrastructure.Scanning;

// Retrieves content from an identified privacy-policy page.
public class PrivacyPolicyFetcher : IPrivacyPolicyFetcher
{
    public Task<PrivacyPolicy> FetchAsync(
        Guid observationId,
        string policyUrl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Browser navigation and text extraction will be added
        // using the shared Playwright infrastructure.
        throw new NotImplementedException(
            "Privacy-policy fetching is not implemented yet.");
    }
}