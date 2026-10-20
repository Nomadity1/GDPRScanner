using GDPRScanner.Infrastructure.Storage.Findings;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Rules.PrivacyPolicy;
using GDPRScanner.Domain.Entities;
using Xunit;

namespace GDPRScanner.Infrastructure.Tests.PrivacyPolicy;

public sealed class PrivacyPolicyFindingsIntegrationTests
{
    [Fact]
    public async Task Observation_IsEvaluatedAndFindingsAreStored()
    {
        var scanId = Guid.NewGuid();

        var observation = new PrivacyPolicyObservation(
            PolicyDetectionStatus.NotDetected,
            searchCompleted: true);

        var context = new ScanAnalysisContext();
        context.PolicyObservation = observation;

        var engine = new PrivacyPolicyRulesEngine(
        [
            new PrivacyPolicyFoundRule(),
            new PrivacyPolicyNotFoundRule(),
            new PrivacyPolicyCouldNotCheckRule(),
            new PrivacyPolicyRetrievalFailedRule()
        ]);

        var store = new InMemoryFindingStore();

        var findings = engine.Evaluate(context);

        await store.SaveAsync(scanId, findings);

        var storedFindings = await store.GetAsync(scanId);

        var finding = Assert.Single(storedFindings);

        Assert.Equal(
            FindingType.PotentialIssue,
            finding.Type);

        Assert.Equal(
            "PRIVACY_POLICY_NOT_FOUND",
            finding.RuleId);

        Assert.Contains(
            observation.Id,
            finding.SupportingObservationIds);
    }
}
