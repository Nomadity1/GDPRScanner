using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Infrastructure.Tests.TestDoubles;

public sealed class TestPrivacyPolicyFetcher : IPrivacyPolicyFetcher
{
    public Task<PrivacyPolicy> FetchAsync(
        Guid observationId,
        string policyUrl,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException(
            "Policy retrieval is not expected in this worker test.");
    }
}