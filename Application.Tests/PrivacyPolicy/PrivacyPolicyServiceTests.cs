using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using PolicyDocument = GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using Moq;
using GDPRScanner.Application.Services.Analysis;

namespace GDPRScanner.Application.Tests.PrivacyPolicy;

// Tests orchestration without opening a browser or accessing the network.
public class PrivacyPolicyServiceTests
{
    private const string SourceUrl = "https://example.com";
    private const string PolicyUrl = "https://example.com/privacy";
    private readonly ScanAnalysisContext _context = new() { ScanId = Guid.NewGuid() };
    private readonly IReadOnlyCollection<PrivacyPolicyLinkCandidate> _candidates =
        new[] { new PrivacyPolicyLinkCandidate { Href = "/privacy", LinkText = "Privacy policy" } };
    private readonly Mock<IPrivacyPolicyLocator> _locator = new(MockBehavior.Strict);
    private readonly Mock<IPrivacyPolicyFetcher> _fetcher = new(MockBehavior.Strict);

    private PrivacyPolicyService CreateService(
        PrivacyPolicyObservation observation)
    {
        _locator
            .Setup(x => x.Locate(_context.ScanId, SourceUrl, _candidates))
            .Returns(observation);

        return new PrivacyPolicyService(
            _locator.Object,
            _fetcher.Object,
            new PrivacyPolicyAnalyzer());
    }

    private PrivacyPolicyObservation Observation(PolicyDetectionStatus status) =>
    new(
        detectionStatus: status,
        searchCompleted: status != PolicyDetectionStatus.CouldNotCheck,
        policyUrl: status == PolicyDetectionStatus.Found ? PolicyUrl : null)
    {
        ScanId = _context.ScanId,
        SourcePageUrl = SourceUrl
    };

    [Fact]
    public async Task ProcessAsync_ReusesScannerObservationWithoutLocatingAgain()
    {
        var observation = Observation(PolicyDetectionStatus.Found);
        var policy = new PolicyDocument { ObservationId = observation.Id, Text = "Policy text" };
        _fetcher.Setup(x => x.FetchAsync(observation.Id, PolicyUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(policy);
        var service = new PrivacyPolicyService(_locator.Object, _fetcher.Object, new PrivacyPolicyAnalyzer());
        await service.ProcessAsync(_context, observation);
        Assert.Same(observation, _context.PolicyObservation);
        Assert.Equal(observation.Id, _context.PolicyContent!.ObservationId);
        _locator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ProcessAsync_RejectsObservationFromAnotherScan()
    {
        var observation = new PrivacyPolicyObservation(PolicyDetectionStatus.NotDetected, true)
            { ScanId = Guid.NewGuid() };
        var service = new PrivacyPolicyService(_locator.Object, _fetcher.Object, new PrivacyPolicyAnalyzer());
        await Assert.ThrowsAsync<ArgumentException>(() => service.ProcessAsync(_context, observation));
        _fetcher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ProcessAsync_WhenFetchingSucceeds_AttachesContentAndMarksSucceeded()
    {
        var observation = Observation(PolicyDetectionStatus.Found);
        var policy = new PolicyDocument { ObservationId = observation.Id, FinalUrl = PolicyUrl, Text = "Policy text" };
        using var cancellation = new CancellationTokenSource();
        _fetcher.Setup(x => x.FetchAsync(observation.Id, PolicyUrl, cancellation.Token))
            .ReturnsAsync(policy);
        var service = CreateService(observation);

        await service.ProcessAsync(_context, SourceUrl, _candidates, cancellation.Token);

        Assert.Same(observation, _context.PolicyObservation);
        Assert.Same(policy, _context.PolicyContent);
        Assert.Equal(PolicyRetrievalStatus.Succeeded, observation.RetrievalStatus);
        Assert.Null(observation.ErrorMessage);
        _fetcher.Verify(x => x.FetchAsync(observation.Id, PolicyUrl, cancellation.Token), Times.Once);
    }

    [Theory]
    [InlineData(PolicyDetectionStatus.NotDetected)]
    [InlineData(PolicyDetectionStatus.CouldNotCheck)]
    public async Task ProcessAsync_WhenNoPolicyIsFound_DoesNotFetchAndClearsOldContent(PolicyDetectionStatus status)
    {
        var observation = Observation(status);
        observation.ErrorMessage = status == PolicyDetectionStatus.CouldNotCheck ? "Page could not be checked." : null;
        var expectedError = observation.ErrorMessage;
        _context.PolicyContent = new PolicyDocument { Text = "Old content" };
        var service = CreateService(observation);

        await service.ProcessAsync(_context, SourceUrl, _candidates);

        Assert.Same(observation, _context.PolicyObservation);
        Assert.Equal(status, observation.DetectionStatus);
        Assert.Equal(PolicyRetrievalStatus.NotAttempted, observation.RetrievalStatus);
        Assert.Equal(expectedError, observation.ErrorMessage);
        Assert.Null(_context.PolicyContent);
        _fetcher.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(true, "The privacy-policy page took too long to load.")]
    [InlineData(false, "The privacy-policy page could not be retrieved.")]
    public async Task ProcessAsync_WhenRetrievalFails_PreservesDetectedLink(bool timeout, string expectedMessage)
    {
        var observation = Observation(PolicyDetectionStatus.Found);
        Exception failure = timeout ? new TimeoutException("Technical details") : new HttpRequestException("Technical details");
        _fetcher.Setup(x => x.FetchAsync(observation.Id, PolicyUrl, It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);
        var service = CreateService(observation);

        await service.ProcessAsync(_context, SourceUrl, _candidates);

        Assert.Same(observation, _context.PolicyObservation);
        Assert.Equal(PolicyDetectionStatus.Found, observation.DetectionStatus);
        Assert.Equal(PolicyUrl, observation.PolicyUrl);
        Assert.Equal(PolicyRetrievalStatus.Failed, observation.RetrievalStatus);
        Assert.Equal(expectedMessage, observation.ErrorMessage);
        Assert.Null(_context.PolicyContent);
    }

    [Fact]
    public async Task ProcessAsync_WhenAlreadyCancelled_DoesNotCallDependencies()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var service = new PrivacyPolicyService(_locator.Object, _fetcher.Object, new PrivacyPolicyAnalyzer());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ProcessAsync(_context, SourceUrl, _candidates, cancellation.Token));

        _locator.VerifyNoOtherCalls();
        _fetcher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ProcessAsync_WhenCancelledDuringFetch_PropagatesCancellation()
    {
        var observation = Observation(PolicyDetectionStatus.Found);
        using var cancellation = new CancellationTokenSource();
        _fetcher.Setup(x => x.FetchAsync(observation.Id, PolicyUrl, cancellation.Token))
            .Returns(() =>
            {
                cancellation.Cancel();
                return Task.FromCanceled<PolicyDocument>(cancellation.Token);
            });
        var service = CreateService(observation);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ProcessAsync(_context, SourceUrl, _candidates, cancellation.Token));

        Assert.Null(_context.PolicyContent);
        Assert.Equal(PolicyRetrievalStatus.NotAttempted, observation.RetrievalStatus);
        Assert.Null(observation.ErrorMessage);
    }
}
