using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Services.Scanning;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Shared.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GDPRScanner.Infrastructure.Workers;

// Processes queued scans one at a time and publishes status updates.
public class ScanWorker : BackgroundService
{
    private readonly IScanQueue _scanQueue;
    private readonly IScanStateStore _scanStateStore;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ScanWorker> _logger;
    private readonly IScanStatusNotifier _statusNotifier;

    public ScanWorker(
        IScanQueue scanQueue,
        IScanStateStore scanStateStore,
        IServiceScopeFactory scopeFactory,
        ILogger<ScanWorker> logger,
        IScanStatusNotifier statusNotifier)
    {
        _scanQueue = scanQueue;
        _scanStateStore = scanStateStore;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _statusNotifier = statusNotifier;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        try
        {
            // Keep processing jobs until the application stops.
            while (!stoppingToken.IsCancellationRequested)
            {
                // Wait asynchronously when the queue is empty.
                var job = await _scanQueue.DequeueAsync(stoppingToken);

                // Retrieve the state created by ScanService.
                var state = _scanStateStore.Get(job.ScanId);

                if (state is null)
                {
                    _logger.LogWarning(
                        "Scan state was not found for {ScanId}.",
                        job.ScanId);

                    // Skip this job and continue with the next one.
                    continue;
                }

                // Save the running status before publishing it.
                state.Status = ScanStatus.Running;
                state.ErrorMessage = null;
                _scanStateStore.Update(state);

                await TryNotifyStatusChangedAsync(
                    state.Id,
                    state.Status,
                    state.ErrorMessage,
                    stoppingToken);

                // Request cancellation when the application stops
                // or the scan exceeds its time limit.
                using var timeoutCts =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        stoppingToken);

                timeoutCts.CancelAfter(TimeSpan.FromSeconds(60));

                try
                {
                    // Avoid starting the scanner if shutdown was requested.
                    timeoutCts.Token.ThrowIfCancellationRequested();

                    // Create a separate dependency injection scope per job.
                    await using var scope =
                        _scopeFactory.CreateAsyncScope();

                    var scanner = scope.ServiceProvider
                        .GetRequiredService<IWebsiteScanner>();

                    var privacyPolicyService = scope.ServiceProvider
                        .GetRequiredService<PrivacyPolicyService>();

                    // Define a store to save the scan results for later retrieval
                    var privacyPolicyStore = scope.ServiceProvider
                        .GetRequiredService<IPrivacyPolicyStore>();

                    // Define a rules engine to evaluate scan results and generate findings 
                    var policyRulesEngine = scope.ServiceProvider
                        .GetRequiredService<PrivacyPolicyRulesEngine>();

                    // Define stores to save observations collected during the scan
                    var cookieStore = scope.ServiceProvider
                        .GetRequiredService<ICookieObservationStore>();

                    // Define stores to save observations collected during the scan
                    var networkStore = scope.ServiceProvider
                        .GetRequiredService<INetworkObservationStore>();

                    // Use the shared store so later API requests can retrieve this scan's result.
                    var consentStore = scope.ServiceProvider
                        .GetRequiredService<IConsentObservationStore>();

                    var rejectStore = scope.ServiceProvider.GetRequiredService<IRejectResultStore>();
                    var rejectComparison = scope.ServiceProvider.GetRequiredService<RejectComparisonService>();

                    // Accept scenario
                    var acceptResultStore = scope.ServiceProvider
                        .GetRequiredService<IAcceptResultStore>();
                    var acceptComparison = scope.ServiceProvider
                        .GetRequiredService<AcceptComparisonService>();

                    // Finish this scan before taking another job.
                    var scanResult = await scanner.ScanAsync(
                        job.ScanId,
                        job.Url,
                        timeoutCts.Token);

                    // Save every attempted Accept outcome, including failed or missing-control scenarios
                    // Only completed measurements receive a comparison
                    if (scanResult.AcceptResult is { } acceptScenario)
                    {
                        var comparison = acceptComparison.Compare(
                            scanResult.CookieObservations,
                            scanResult.NetworkRequestObservations,
                            acceptScenario);

                        await acceptResultStore.SaveAsync(
                            new AcceptAnalysisResult
                            {
                                ScanId = job.ScanId,
                                Scenario = acceptScenario,
                                Comparison = comparison
                            },
                            timeoutCts.Token);
                    }

                    var targetUri = new Uri(job.Url); 

                    var context = new ScanAnalysisContext
                    {
                        ScanId = state.Id,
                        Target = new ScanTarget
                        {
                            Url = job.Url,
                            StartUrl = targetUri,
                            AllowedHost = targetUri.Host
                        },
                        Status = ScanStatus.Running,
                        // Carry the scanner's consent result into analysis unchanged.
                        // Failed means detection failed; null means no result was supplied.
                        ConsentObservation = scanResult.ConsentObservation
                    };

                    // Register observations collected
                    context.AddCookieObservations(
                        scanResult.CookieObservations);
                    context.AddNetworkRequestObservations(
                        scanResult.NetworkRequestObservations);

                    // Preserve the scenario outcome even when Reject could not be completed.
                    if (scanResult.RejectResult is { } rejectResult)
                    {
                        context.RejectStatus = rejectResult.Status;
                        context.RejectErrorMessage = rejectResult.ErrorMessage;

                        // Only completed measurements can be compared as after-Reject evidence.
                        if (rejectResult.Status == RejectScenarioStatus.Completed)
                        {
                            context.AddCookieObservations(rejectResult.Cookies);
                            context.AddNetworkRequestObservations(
                                rejectResult.NetworkRequests);
                        }
                    }

                    if (scanResult.AcceptResult is { } acceptResult)
                    {
                        context.AcceptStatus = acceptResult.Status;
                        context.AcceptErrorMessage = acceptResult.ErrorMessage;
                        // Only completed measurements can be compared as after-Accept evidence.
                        if (acceptResult.Status == AcceptScenarioStatus.Completed)
                        {
                            context.AddCookieObservations(acceptResult.Cookies);
                            context.AddNetworkRequestObservations(
                                acceptResult.NetworkRequests);
                        }
                    }
                    // Continue with Privacy Policy processing 
                    await privacyPolicyService.ProcessAsync(
                        context,
                        scanResult.PrivacyPolicyObservation
                            ?? throw new InvalidOperationException("Scanner returned no policy observation."),
                        timeoutCts.Token);

                    // Call the rules engine to evaluate scan results
                    policyRulesEngine.Evaluate(context);

                    if (context.PolicyObservation is not null)
                    {
                        // Save the scan results and findings to the store
                        privacyPolicyStore.Save(new PrivacyPolicyResult
                        {
                            Observation = context.PolicyObservation,
                            Content = context.PolicyContent,

                            Findings = context.Findings.ToArray()
                        });
                    }

                    // Save the observations to the stores for later retrieval
                    await cookieStore.SaveAsync(
                        job.ScanId,
                        scanResult.CookieObservations,
                        timeoutCts.Token);

                    await networkStore.SaveAsync(
                        job.ScanId,
                        scanResult.NetworkRequestObservations,
                        timeoutCts.Token);

                    // Save real detection results, including NotDetected and Failed, before Completed.
                    // Leave a missing observation absent instead of inventing a successful search.
                    if (context.ConsentObservation is not null)
                    {
                        await consentStore.SaveAsync(
                            context.ConsentObservation,
                            timeoutCts.Token);
                    }

                    if (scanResult.RejectResult is { } scenario)
                    {
                        // Compare only the original BeforeConsent lists, not the mixed context lists.
                        // The service returns null for missing or failed Reject measurements.
                        var comparison = rejectComparison.Compare(
                            scanResult.CookieObservations,
                            scanResult.NetworkRequestObservations,
                            scenario);

                        // Save status, evidence and comparison before announcing Completed.
                        await rejectStore.SaveAsync(new RejectAnalysisResult
                        {
                            ScanId = job.ScanId,
                            Scenario = scenario,
                            Comparison = comparison
                        }, timeoutCts.Token);
                    }

                    // Do not mark a cancelled scan as successful.
                    timeoutCts.Token.ThrowIfCancellationRequested();

                    state.Status = ScanStatus.Completed;
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    // The application is shutting down.
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage =
                        "The scan was interrupted because the service stopped.";
                }
                catch (OperationCanceledException)
                    when (timeoutCts.IsCancellationRequested)
                {
                    // The scan exceeded its time limit.
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage =
                        "The scan exceeded the time limit.";
                }
                catch (Exception ex)
                {
                    // Mark this scan as failed and allow subsequent jobs.
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage =
                        "The scan could not be completed.";

                    // Keep technical exception details in the server logs.
                    _logger.LogError(
                        ex,
                        "Scan {ScanId} failed.",
                        job.ScanId);
                }
                finally
                {
                    // Save the final status before publishing it.
                    _scanStateStore.Update(state);

                    await TryNotifyStatusChangedAsync(
                        state.Id,
                        state.Status,
                        state.ErrorMessage,
                        stoppingToken);
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown while waiting for the next queued job.
        }
    }

    // Notification failures must not change the scan outcome.
    private async Task TryNotifyStatusChangedAsync(
        Guid scanId,
        ScanStatus status,
        string? errorMessage,
        CancellationToken cancellationToken)
    {
        // Skip notifications when application shutdown has been requested.
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        try
        {
            // Request cancellation if notification delivery takes too long.
            using var timeoutCts =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);

            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            await _statusNotifier.NotifyStatusChangedAsync(
                scanId,
                status,
                errorMessage,
                timeoutCts.Token);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Ignore notification cancellation during application shutdown.
        }
        catch (Exception ex)
        {
            // Log delivery failures without changing the saved scan status.
            _logger.LogWarning(
                ex,
                "Could not publish status {Status} for scan {ScanId}.",
                status,
                scanId);
        }
    }
}