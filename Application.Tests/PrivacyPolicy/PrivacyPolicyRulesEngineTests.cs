using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Rules.PrivacyPolicy;
using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Tests.PrivacyPolicy;

public sealed class PrivacyPolicyRulesEngineTests
{
    private static PrivacyPolicyRulesEngine CreateEngine()
    {
        return new PrivacyPolicyRulesEngine(
        [
            new PrivacyPolicyFoundRule(),
            new PrivacyPolicyNotFoundRule(),
            new PrivacyPolicyCouldNotCheckRule(),
            new PrivacyPolicyRetrievalFailedRule()
        ]);
    }

    private static ScanAnalysisContext CreateContext(
        PrivacyPolicyObservation observation)
    {
        var context = new ScanAnalysisContext();
        context.PolicyObservation = observation;
        return context;
    }

    [Fact]
    public void DetectedPolicyLink_ProducesObservedFinding()
    {
        var observation = new PrivacyPolicyObservation(
            PolicyDetectionStatus.Found,
            searchCompleted: true,
            policyUrl: "https://example.com/privacy",
            retrievalStatus: PolicyRetrievalStatus.Succeeded);

        var context = CreateContext(observation);

        var findings = CreateEngine().Evaluate(context);

        var finding = Assert.Single(findings);

        Assert.Equal(
            FindingType.Observed,
            finding.Type);

        Assert.Equal(
            "PRIVACY_POLICY_FOUND",
            finding.RuleId);

        Assert.Contains(
            observation.Id,
            finding.SupportingObservationIds);

        Assert.DoesNotContain(
            "GDPR compliant",
            finding.Description,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SuccessfulSearchWithoutPolicy_ProducesPotentialIssue()
    {
        var observation = new PrivacyPolicyObservation(
            PolicyDetectionStatus.NotDetected,
            searchCompleted: true);

        var context = CreateContext(observation);

        var findings = CreateEngine().Evaluate(context);

        var finding = Assert.Single(findings);

        Assert.Equal(
            FindingType.PotentialIssue,
            finding.Type);

        Assert.Equal(
            "PRIVACY_POLICY_NOT_FOUND",
            finding.RuleId);

        Assert.Contains(
            observation.Id,
            finding.SupportingObservationIds);

        Assert.Contains(
            "search scope",
            finding.Description,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NavigationFailure_DoesNotProduceMissingPolicyFinding()
    {
        var observation = new PrivacyPolicyObservation(
            PolicyDetectionStatus.CouldNotCheck,
            searchCompleted: false,
            errorMessage: "Navigation failed");

        var context = CreateContext(observation);

        var findings = CreateEngine().Evaluate(context);

        Assert.DoesNotContain(
            findings,
            finding =>
                finding.RuleId == "PRIVACY_POLICY_NOT_FOUND");

        var manualReview = Assert.Single(findings);

        Assert.Equal(
            FindingType.ManualReviewRequired,
            manualReview.Type);
    }

    [Fact]
    public void FailedPolicyRetrieval_ProducesManualReviewFinding()
    {
        var observation = new PrivacyPolicyObservation(
            PolicyDetectionStatus.Found,
            searchCompleted: true,
            policyUrl: "https://example.com/privacy",
            retrievalStatus: PolicyRetrievalStatus.Failed);

        var context = CreateContext(observation);

        var findings = CreateEngine().Evaluate(context);

        Assert.Equal(2, findings.Count);

        var observed = Assert.Single(
            findings, f => f.RuleId == 
            "PRIVACY_POLICY_FOUND");

        var manualReview = Assert.Single(
            findings, f => f.RuleId == 
            "PRIVACY_POLICY_RETRIEVAL_FAILED");

        Assert.Equal(
            FindingType.Observed, observed.Type);

        Assert.Equal(
            FindingType.ManualReviewRequired,
            manualReview.Type);

        Assert.Contains(
            observation.Id,
            manualReview.SupportingObservationIds);
    }

    [Fact]
    public void IncompleteSearch_RequiresManualReview()
    {
        var observation = new PrivacyPolicyObservation(
            PolicyDetectionStatus.CouldNotCheck,
            searchCompleted: false);

        var context = CreateContext(observation);

        var findings = CreateEngine().Evaluate(context);

        var finding = Assert.Single(findings);

        Assert.Equal(
            FindingType.ManualReviewRequired,
            finding.Type);

        Assert.NotEqual(
            "PRIVACY_POLICY_NOT_FOUND",
            finding.RuleId);
    }
}
