using PolicyDocument = GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy;
using GDPRScanner.Infrastructure.Storage.PrivacyPolicy;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;

namespace GDPRScanner.Infrastructure.Tests.PrivacyPolicy;

public class PrivacyPolicyObservationStorageTests
{
    [Theory]
    [InlineData(PolicyDetectionStatus.NotDetected, PolicyRetrievalStatus.NotAttempted)]
    [InlineData(PolicyDetectionStatus.CouldNotCheck, PolicyRetrievalStatus.NotAttempted)]
    [InlineData(PolicyDetectionStatus.Found, PolicyRetrievalStatus.Failed)]
    public void Save_WithoutContent_PreservesObservation(
        PolicyDetectionStatus detection, PolicyRetrievalStatus retrieval)
    {
        var store = new InMemoryPrivacyPolicyStore();
        var observation = new PrivacyPolicyObservation(
            detection,
            searchCompleted: detection != PolicyDetectionStatus.CouldNotCheck,
            policyUrl: detection == PolicyDetectionStatus.Found 
            ? "https://example.com/privacy" : null,
            retrievalStatus: retrieval,
            errorMessage: detection == PolicyDetectionStatus.NotDetected ? null : "Could not read page.")
        {
            ScanId = Guid.NewGuid()
        };
        store.Save(new PrivacyPolicyResult { Observation = observation });
        var result = store.Get(observation.ScanId);
        Assert.NotNull(result);
        Assert.Null(result.Content);
        Assert.Equal(observation.Id, result.Observation.Id);
        Assert.Equal(detection, result.Observation.DetectionStatus);
        Assert.Equal(retrieval, result.Observation.RetrievalStatus);
        Assert.Equal(observation.PolicyUrl, result.Observation.PolicyUrl);
        Assert.Equal(observation.ErrorMessage, result.Observation.ErrorMessage);
    }

    [Fact]
    public void SavedObservation_IsIsolatedFromCallerMutations()
    {
        var store = new InMemoryPrivacyPolicyStore();
        var observation = new PrivacyPolicyObservation(
            PolicyDetectionStatus.CouldNotCheck,
            searchCompleted: false)
        {
            ScanId = Guid.NewGuid()
        };
        store.Save(new PrivacyPolicyResult { Observation = observation });
        observation.ErrorMessage = "Changed after saving";
        var result = store.Get(observation.ScanId)!;
        Assert.Null(result.Observation.ErrorMessage);
        result.Observation.ErrorMessage = "Changed after reading";
        Assert.Null(store.Get(observation.ScanId)!.Observation.ErrorMessage);
    }

    [Fact]
    public void Save_ContentFromAnotherObservation_IsRejected()
    {
        var store = new InMemoryPrivacyPolicyStore();
        var observation = new PrivacyPolicyObservation(
            PolicyDetectionStatus.CouldNotCheck,
            searchCompleted: false)
        {
            ScanId = Guid.NewGuid()
        };
        Assert.Throws<ArgumentException>(() => store.Save(new PrivacyPolicyResult
        {
            Observation = observation,
            Content = new PolicyDocument { ObservationId = Guid.NewGuid() }
        }));
        Assert.Null(store.Get(observation.ScanId));
    }
}
