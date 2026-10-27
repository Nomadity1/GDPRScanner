using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Shared.Enums;
using GDPRScanner.Application.Analysis;
using GDPRScanner.Application.Abstractions.Scanning;

namespace GDPRScanner.Application.Services.PrivacyPolicy;

// Coordinates privacy-policy detection and content retrieval.
public class PrivacyPolicyService
{
    private readonly IPrivacyPolicyLocator _locator;
    private readonly IPrivacyPolicyFetcher _fetcher;
    private readonly IPrivacyPolicyAnalyzer _analyzer;
    private readonly IScanProgressReporter? _progress;

    public PrivacyPolicyService(
        IPrivacyPolicyLocator locator,
        IPrivacyPolicyFetcher fetcher,
        IPrivacyPolicyAnalyzer analyzer, IScanProgressReporter? progress = null)
    {
        _locator = locator;
        _fetcher = fetcher;
        _analyzer = analyzer;
        _progress = progress;
    }
    // Processes the scan context by locating and retrieving the privacy policy.
    public async Task ProcessAsync(
    ScanAnalysisContext context,
    string sourcePageUrl,
    IReadOnlyCollection<PrivacyPolicyLinkCandidate> candidates,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(candidates);

        cancellationToken.ThrowIfCancellationRequested();

        // Clear content from any previous processing attempt.
        context.PolicyContent = null;

        // Locate a possible policy link among the collected candidates.
        var observation = _locator.Locate(
            context.ScanId,
            sourcePageUrl,
            candidates);

        await ProcessAsync(context, observation, cancellationToken);
    }

    // Reuse the scanner observation so its identity and evidence survive retrieval.
    public async Task ProcessAsync(
        ScanAnalysisContext context,
        PrivacyPolicyObservation observation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(observation);
        cancellationToken.ThrowIfCancellationRequested();
        if (observation.ScanId != context.ScanId)
            throw new ArgumentException("The observation belongs to another scan.", nameof(observation));
        context.PolicyContent = null;
        context.PolicyObservation = observation;

        // Preserve the detection outcome when no policy was found.
        if (observation.DetectionStatus != PolicyDetectionStatus.Found)
        {
            return;
        }

        // A detected policy must have an address before retrieval can start.
        if (string.IsNullOrWhiteSpace(observation.PolicyUrl))
        {
            observation.RetrievalStatus = PolicyRetrievalStatus.Failed;
            observation.ErrorMessage =
                "A policy was detected, but its address is unavailable.";
            return;
        }

        try
        {
            await (_progress?.ReportAsync(ScanPhase.RetrievingPolicy, cancellationToken) ?? Task.CompletedTask);
            // Fetch and extract the content using the supplied implementation.
            var policy = await _fetcher.FetchAsync(
                observation.Id,
                observation.PolicyUrl,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            context.PolicyContent = policy;
            // Analyse the retrieved policy text and preserve the results
            // together with the fetched policy content.
            await (_progress?.ReportAsync(ScanPhase.AnalysingPolicy, cancellationToken) ?? Task.CompletedTask);
            cancellationToken.ThrowIfCancellationRequested();
            policy.AnalysisObservations = _analyzer.Analyze(policy);
            observation.RetrievalStatus = PolicyRetrievalStatus.Succeeded;
            observation.ErrorMessage = null;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Let the worker handle scan cancellation or its overall timeout.
            throw;
        }
        catch (TimeoutException)
        {
            // Keep the detected link even when retrieval times out.
            observation.RetrievalStatus = PolicyRetrievalStatus.Failed;
            observation.ErrorMessage =
                "The privacy-policy page took too long to load.";
        }
        catch (HttpRequestException)
        {
            // Keep the detected link when an HTTP retrieval attempt fails.
            observation.RetrievalStatus = PolicyRetrievalStatus.Failed;
            observation.ErrorMessage =
                "The privacy-policy page could not be retrieved.";
        }
    }
}

