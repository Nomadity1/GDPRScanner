using PolicyDocument = GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;

namespace GDPRScanner.Infrastructure.Tests.TestDoubles;

public sealed class TestPrivacyPolicyFetcher : IPrivacyPolicyFetcher
{
    public Task<PolicyDocument> FetchAsync(
        Guid observationId,
        string policyUrl,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException(
            "Policy retrieval is not expected in this worker test.");
    }
}