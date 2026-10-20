using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;

namespace GDPRScanner.Infrastructure.Tests.TestDoubles;

public sealed class TestPrivacyPolicyLocator : IPrivacyPolicyLocator
{
    public PrivacyPolicyObservation Locate(
        Guid scanId,
        string sourcePageUrl,
        IReadOnlyCollection<PrivacyPolicyLinkCandidate> candidates)
    {
        return new PrivacyPolicyObservation(
            PolicyDetectionStatus.NotDetected,
            searchCompleted: true)
        {
            ScanId = scanId,
            SourcePageUrl = sourcePageUrl
        };
    }
}