using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using System.Collections.Concurrent;

namespace GDPRScanner.Infrastructure.Storage.PrivacyPolicy;

// Stores retrieved policy content in memory until the application stops.
public class InMemoryPrivacyPolicyStore : IPrivacyPolicyStore
{
    private readonly ConcurrentDictionary<Guid, PrivacyPolicyResult> _policies = new();

    public void Save(PrivacyPolicyResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(result.Observation);
        if (result.Content is not null &&
            result.Content.ObservationId != result.Observation.Id)
        {
            throw new ArgumentException("Content must belong to the supplied observation.", nameof(result));
        }

        // Add new content or replace the existing content for this scan.
        _policies[result.Observation.ScanId] = Copy(result);
    }

    public PrivacyPolicyResult? Get(Guid scanId)
    {
        // Return null when no policy content has been saved.
        return _policies.TryGetValue(scanId, out var policy)
            ? Copy(policy)
            : null;
    }

    // Copy mutable observations so callers cannot change saved state indirectly.
    private static PrivacyPolicyResult Copy(PrivacyPolicyResult result)
    {
        var observation = result.Observation;
        return new PrivacyPolicyResult
        {
            Observation = new PrivacyPolicyObservation(
                observation.DetectionStatus,
                observation.SearchCompleted,
                observation.PolicyUrl,
                observation.RetrievalStatus,
                observation.ErrorMessage)
            {
                Id = observation.Id,
                ScanId = observation.ScanId,
                SourcePageUrl = observation.SourcePageUrl,
                MatchedLinkText = observation.MatchedLinkText,
                ObservedAtUtc = observation.ObservedAtUtc
            },
            Content = result.Content,

            // Copy the collection so changes to the original list do not affect storage.
            Findings = result.Findings.ToArray()
        };
    }
}
