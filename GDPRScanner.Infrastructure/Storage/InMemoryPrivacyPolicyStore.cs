using System.Collections.Concurrent;
using GDPRScanner.Application.Abstractions;
using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Infrastructure.Storage;

// Stores retrieved policy content in memory until the application stops.
public class InMemoryPrivacyPolicyStore : IPrivacyPolicyStore
{
    private readonly ConcurrentDictionary<Guid, PrivacyPolicy> _policies = new();

    public void Save(Guid scanId, PrivacyPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);

        // Add new content or replace the existing content for this scan.
        _policies[scanId] = policy;
    }

    public PrivacyPolicy? Get(Guid scanId)
    {
        // Return null when no policy content has been saved.
        return _policies.TryGetValue(scanId, out var policy)
            ? policy
            : null;
    }
}