using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Domain.Enums;

namespace GDPRScanner.Infrastructure.Tests.TestDoubles;

public sealed class TestPrivacyPolicyLocator : IPrivacyPolicyLocator
{
    public PrivacyPolicyObservation Locate(
        Guid scanId,
        string sourcePageUrl,
        IReadOnlyCollection<PrivacyPolicyLinkCandidate> candidates)
    {
        return new PrivacyPolicyObservation
        {
            ScanId = scanId,
            SourcePageUrl = sourcePageUrl,
            DetectionStatus = PolicyDetectionStatus.NotDetected,
            RetrievalStatus = PolicyRetrievalStatus.NotAttempted
        };
    }
}