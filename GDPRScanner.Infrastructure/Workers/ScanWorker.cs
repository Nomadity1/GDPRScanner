using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Abstractions.ThirdParties;
using GDPRScanner.Application.Analysis;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Services.Scanning;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Infrastructure.Diagnostics;
using GDPRScanner.Infrastructure.Storage.Findings;
using GDPRScanner.Shared.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;

namespace GDPRScanner.Infrastructure.Workers;

// Processes queued scans one at a time and publishes status updates.
public class ScanWorker : BackgroundService
{
    private readonly IScanQueue _scanQueue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ScanWorker> _logger;
    private readonly IScanStatusNotifier _statusNotifier;
    private readonly ScanCancellationService _cancellation;

    // Allows the worker to request application shutdown if scan cleanup fails.
    // Nullable because some tests create the worker without an application host.
    private readonly IHostApplicationLifetime? _applicationLifetime;

    // Maximum time allowed for scan processing before cancellation is requested.
    private readonly TimeSpan _scanBudget;

    // Extra time allowed for scan work and cleanup to finish after cancellation.
    // The worker must wait for this before deciding whether another job can start.
    private readonly TimeSpan _cleanupGrace;
    private readonly TimeProvider _timeProvider;

    // Production reads its processing budget from configuration and allows 15 more seconds for cleanup.
    public ScanWorker(
        IScanQueue scanQueue,
        IScanStateStore scanStateStore,
        IServiceScopeFactory scopeFactory,
        ILogger<ScanWorker> logger,
        IScanStatusNotifier statusNotifier,
        IHostApplicationLifetime? applicationLifetime = null,
        ScanCancellationService? cancellation = null,
        IOptions<ScanWorkerOptions>? options = null)
        : this(scanQueue, scanStateStore, scopeFactory, logger, statusNotifier,
            TimeSpan.FromSeconds((options?.Value ?? new ScanWorkerOptions()).TimeoutSeconds),
            TimeSpan.FromSeconds(15), applicationLifetime, cancellation)
    {
    }

    // Tests can supply shorter budgets without changing the production limits.
    internal ScanWorker(IScanQueue scanQueue, IScanStateStore scanStateStore,
        IServiceScopeFactory scopeFactory, ILogger<ScanWorker> logger, IScanStatusNotifier statusNotifier,
        TimeSpan scanBudget, TimeSpan cleanupGrace, IHostApplicationLifetime? applicationLifetime = null,
        ScanCancellationService? cancellation = null, TimeProvider? timeProvider = null)
    {
        _scanQueue = scanQueue;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _statusNotifier = statusNotifier;
        _cancellation = cancellation ?? new ScanCancellationService(scanStateStore, scanQueue);
        _applicationLifetime = applicationLifetime;
        _scanBudget = scanBudget;
        _cleanupGrace = cleanupGrace;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation("Scan worker started with a {BudgetSeconds} second processing budget.",
            _scanBudget.TotalSeconds);
        try
        {
            // Keep processing jobs until the application stops.
            while (!stoppingToken.IsCancellationRequested)
            {
                // Wait asynchronously when the queue is empty.
                var job = await _scanQueue.DequeueAsync(stoppingToken);

                // Retrieve the state created by ScanService.
                // Atomically claim the job; a cancelled queued job must never start.
                var state = _cancellation.TryStart(job.ScanId, out var userCancellation);

                if (state is null)
                {
                    _logger.LogWarning(
                        "Scan {ScanId} is missing or no longer queued; skipping it.",
                        job.ScanId);

                    // Skip this job and continue with the next one.
                    continue;
                }

                // Measure the job duration for the final log entry; this timer does not cancel work.
                var jobTimer = Stopwatch.StartNew();
                // Remember unsafe cleanup so the worker can stop after saving the final status.
                var cleanupFailed = false;
                _logger.LogInformation("Scan {ScanId}: dequeued.", job.ScanId);
                // TryStart saved Running before this notification.

                await TryNotifyStatusChangedAsync(
                    state.Id,
                    state.Status,
                    state.ErrorMessage,
                    stoppingToken);

                // Request cancellation when the application stops
                // or the scan exceeds its time limit.
                // Use one processing deadline across all stages of this job.
                using var scanDeadline = new CancellationTokenSource(_scanBudget, _timeProvider);
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(
                    stoppingToken, userCancellation, scanDeadline.Token);

                try
                {
                    // Avoid starting the scanner if shutdown was requested.
                    timeoutCts.Token.ThrowIfCancellationRequested();

                    // Create a separate dependency injection scope per job.
                    await using var scope =
                        _scopeFactory.CreateAsyncScope();

                    var progress = scope.ServiceProvider.GetService<IScanProgressReporter>();
                    progress?.Initialize(job.ScanId);

                    var scanner = scope.ServiceProvider
                        .GetRequiredService<IWebsiteScanner>();

                    // ----------------------------------------------- 
                    // -------------- FORM OBSERVATIONS -------------- 
                    // ----------------------------------------------- 
                    // Register form observations collected
                    var formRulesEngine = scope.ServiceProvider
                        .GetRequiredService<FormRulesEngine>();
                    // Call the rules engine to evaluate form scan results
                    var formStore = scope.ServiceProvider
                        .GetRequiredService<IFormObservationStore>();
                    // ----------------------------------------------- 

                    var privacyPolicyService = scope.ServiceProvider
                        .GetRequiredService<PrivacyPolicyService>();

                    // Define a store to save the scan results for later retrieval
                    var privacyPolicyStore = scope.ServiceProvider
                        .GetRequiredService<IPrivacyPolicyStore>();

                    // Define a rules engine to evaluate scan results and generate findings 
                    var policyRulesEngine = scope.ServiceProvider
                        .GetRequiredService<PrivacyPolicyRulesEngine>();

                    // Define a service to analyze the results of the consent scan and generate findings
                    var consentAnalyzer = scope.ServiceProvider
                        .GetRequiredService<ConsentAnalyzer>();

                    var findingStore = scope.ServiceProvider
                        .GetRequiredService<IFindingStore>();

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
                    var acceptResultStore = scope.ServiceProvider.GetRequiredService<IAcceptResultStore>();
                    var acceptComparison = scope.ServiceProvider.GetRequiredService<AcceptComparisonService>();

                    // Finish this scan before taking another job.
                    var scanResult = await AwaitOperationAsync(scanner.ScanAsync(
                        job.ScanId, job.Url, timeoutCts.Token), timeoutCts.Token);

                    // Save the form observations for later retrieval
                    var formResultStore = scope.ServiceProvider.GetRequiredService<IFormObservationStore>();
                    await formResultStore.SaveFormObservationsAsync(
                        job.ScanId,
                        scanResult.FormObservations,
                        timeoutCts.Token);

                    var bookingStore = scope.ServiceProvider.GetService<IBookingObservationStore>();
                    if (bookingStore is not null)
                        await bookingStore.SaveAsync(job.ScanId, scanResult.BookingObservations, timeoutCts.Token);

                    // Save the Accept scenario result and comparison for later retrieval
                    AcceptComparisonResult? acceptComparisonResult = null;

                    if (scanResult.AcceptResult is { } acceptScenario)
                    {
                        acceptComparisonResult = acceptComparison.Compare(
                            scanResult.CookieObservations,
                            scanResult.NetworkRequestObservations,
                            acceptScenario);

                        await acceptResultStore.SaveAsync(
                            new AcceptAnalysisResult
                            {
                                ScanId = job.ScanId,
                                Scenario = acceptScenario,
                                Comparison = acceptComparisonResult
                            },
                            timeoutCts.Token);
                    }

                    // Save the Reject scenario result and comparison for later retrieval
                    RejectComparisonResult? rejectComparisonResult = null;

                    if (scanResult.RejectResult is { } scenario)
                    {
                        rejectComparisonResult = rejectComparison.Compare(
                            scanResult.CookieObservations,
                            scanResult.NetworkRequestObservations,
                            scenario);

                        await rejectStore.SaveAsync(
                            new RejectAnalysisResult
                            {
                                ScanId = job.ScanId,
                                Scenario = scenario,
                                Comparison = rejectComparisonResult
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
                        CookieInformationObservation = scanResult.CookieInformationObservation,
                        // Carry the scanner's consent result into analysis unchanged.
                        // Failed means detection failed; null means no result was supplied.
                        ConsentObservation = scanResult.ConsentObservation
                    };

                    // ----------------------------------------------- 
                    // ------- REGISTER OBSERVATIONS COLLECTED -------
                    // ----------------------------------------------- 

                    context.AddCookieObservations(scanResult.CookieObservations);
                    context.AddNetworkRequestObservations(scanResult.NetworkRequestObservations);
                    context.AddFormObservations(scanResult.FormObservations);

                    if (scanResult.RejectResult is { } rejectResult)
                    {
                        context.RejectStatus = rejectResult.Status;
                        context.RejectErrorMessage = rejectResult.ErrorMessage;
                        // Preserve the original observations, including PartyType and ConsentState.
                        // A failed measurement must not become evidence of the state after Reject.
                        if (rejectResult.Status == RejectScenarioStatus.Completed)
                        {
                            context.AddCookieObservations(rejectResult.Cookies);
                            context.AddNetworkRequestObservations(rejectResult.NetworkRequests);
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

                    // Summarize only the measurements admitted to this context above.
                    // Failed or unsupported scenarios cannot supply after-consent evidence.
                    var thirdPartyAggregator = scope.ServiceProvider
                        .GetRequiredService<IThirdPartyDomainAggregator>();
                    context.AddThirdPartyDomainObservations(thirdPartyAggregator.Aggregate(
                        context.CookieObservations, context.NetworkRequestObservations));

                    // Continue with Privacy Policy processing 
                    using (new ScanStage(_logger, job.ScanId, "Policy analysis and retrieval"))
                    {
                        await AwaitOperationAsync(privacyPolicyService.ProcessAsync(
                            context,
                            scanResult.PrivacyPolicyObservation
                                ?? throw new InvalidOperationException("Scanner returned no policy observation."),
                            timeoutCts.Token), timeoutCts.Token);
                    }

                    await (progress?.ReportAsync(ScanPhase.SavingResults, timeoutCts.Token) ?? Task.CompletedTask);

                    // Call the rules engine to evaluate scan results
                    if (scanResult.FormStatus == FormScanStatus.Completed)
                        formRulesEngine.Evaluate(context);
                    policyRulesEngine.Evaluate(context);

                    // Call the consent analyzer to evaluate scan results
                    var policyFindings = context.Findings.ToArray();

                    if (context.PolicyObservation is not null)
                    {
                        // Save the scan results and findings to the store
                        privacyPolicyStore.Save(new PrivacyPolicyResult
                        {
                            Observation = context.PolicyObservation,
                            Content = context.PolicyContent,

                            Findings = policyFindings
                        });
                    }


                    // Analyze the consent scan results and generate findings
                    consentAnalyzer.Analyze(new ConsentAnalysisInput
                    {
                        Context = context,

                        BeforePageUrl = scanResult.SourcePageUrl,
                        BeforeCookies = scanResult.CookieObservations,
                        BeforeRequests = scanResult.NetworkRequestObservations,

                        RejectResult = scanResult.RejectResult,
                        AcceptResult = scanResult.AcceptResult,

                        RejectComparison = rejectComparisonResult,
                        AcceptComparison = acceptComparisonResult
                    });

                    await findingStore.SaveAsync(
                        job.ScanId,
                        context.Findings.ToArray(),
                        timeoutCts.Token);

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

                    if (scanResult.RejectResult is { } rejectScenario)
                    {
                        //// Compare only the original BeforeConsent lists, not the mixed context lists.
                        //// The service returns null for missing or failed Reject measurements.
                        //var comparison = rejectComparison.Compare(
                        //    scanResult.CookieObservations,
                        //    scanResult.NetworkRequestObservations,
                        //    scenario);

                        // Save status, evidence and comparison before announcing Completed.
                        await rejectStore.SaveAsync(new RejectAnalysisResult
                        {
                            ScanId = job.ScanId,
                            Scenario = rejectScenario,
                            Comparison = rejectComparisonResult
                        }, timeoutCts.Token);
                    }

                    // Publish completion only after the derived third-party summary is saved.
                    // Result requests read this snapshot and never repeat the browser scan.
                    var thirdPartyStore = scope.ServiceProvider.GetRequiredService<IThirdPartyDomainStore>();
                    await thirdPartyStore.SaveAsync(job.ScanId, context.ThirdPartyDomainObservations,
                        timeoutCts.Token);

                    // Do not mark a cancelled scan as successful.
                    timeoutCts.Token.ThrowIfCancellationRequested();

                    // Store the immutable observation in the same snapshot as scan completion.
                    state.CookieInformationObservation = context.CookieInformationObservation;
                    state.BeforeChoiceCookieSnapshotCount = scanResult.BeforeChoiceCookieSnapshotCount;
                    state.FormStatus = scanResult.FormStatus;
                    state.Status = ScanStatus.Completed;
                }
                // Unfinished browser work is different from a normal scan failure: do not run another job.
                catch (ScanCleanupException ex)
                {
                    cleanupFailed = true;
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage = "The scan was stopped because browser cleanup failed.";
                    _logger.LogCritical(ex,
                        "Scan {ScanId}: cleanup failed. Stopping the application; no further jobs will be started.", job.ScanId);
                }
                catch (OperationCanceledException) when (userCancellation.IsCancellationRequested)
                {
                    // AwaitOperationAsync has waited for scan cleanup before confirming cancellation.
                    state.Status = ScanStatus.Cancelled;
                    state.ErrorMessage = null;
                    _logger.LogInformation("Scan {ScanId}: cancelled by the user.", job.ScanId);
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
                    _logger.LogWarning("Scan {ScanId}: exceeded {BudgetSeconds} second budget.",
                        job.ScanId, _scanBudget.TotalSeconds);
                    // The scan exceeded its time limit.
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage =
                        "The scan exceeded the time limit.";
                }
                catch (HttpRequestException ex) when (ex.StatusCode is not null)
                {
                    state.Status = ScanStatus.Failed;
                    var statusCode = (int)ex.StatusCode.Value;
                    // Explain common website responses without claiming to know why access was refused.
                    // Never expose arbitrary exception text or remote HTML in the user-facing message.
                    state.ErrorMessage = statusCode switch
                    {
                        403 => "The website denied the scanner access (HTTP 403). Automated visits may be restricted.",
                        401 => "The website requires authentication (HTTP 401). The scanner could not access the page.",
                        404 => "The requested page was not found (HTTP 404). Check the website address.",
                        429 => "The website is limiting requests (HTTP 429). Try again later.",
                        _ => $"The website returned HTTP {statusCode}, so the scan could not be completed."
                    };
                    _logger.LogWarning(ex, "Scan {ScanId}: website returned HTTP {StatusCode}.", job.ScanId, statusCode);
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
                    // Resolve a cancellation racing with completion, then release this job's token source.
                    _cancellation.Finish(state, cleanupFailed);
                    _logger.LogInformation("Scan {ScanId}: finished with {Status} after {ElapsedMs} ms.",
                        job.ScanId, state.Status, jobTimer.ElapsedMilliseconds);

                    await TryNotifyStatusChangedAsync(
                        state.Id,
                        state.Status,
                        state.ErrorMessage,
                        stoppingToken);
                }
                // Request host shutdown instead of letting unfinished scans accumulate in the background.
                if (cleanupFailed)
                {
                    _applicationLifetime?.StopApplication();
                    return;
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown while waiting for the next queued job.
        }
    }

    // Apply the same cancellation and cleanup rules to operations that return a result.
    private async Task<T> AwaitOperationAsync<T>(Task<T> operation, CancellationToken token)
    {
        await AwaitOperationAsync((Task)operation, token);
        return await operation;
    }

    // WaitAsync stops our wait when cancelled; it does not forcibly stop the underlying task.
    private async Task AwaitOperationAsync(Task operation, CancellationToken token)
    {
        try { await operation.WaitAsync(token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Cancellation requests closure inside the scanner; do not start another job
            // until its task has actually finished, including browser/driver cleanup.
            try { await operation.WaitAsync(_cleanupGrace, _timeProvider); }
            catch (TimeoutException) when (!operation.IsCompleted)
            {
                // Read any later exception so a task that outlives this wait cannot leave an unobserved fault.
                _ = operation.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
                throw new ScanCleanupException("Scan work did not stop after cancellation and cleanup grace.");
            }
            catch (ScanCleanupException) { throw; }
            catch when (operation.IsCompleted) { /* Cancellation can close pending browser calls. */ }
            // After cleanup, preserve cancellation so this scan is reported as interrupted or timed out.
            token.ThrowIfCancellationRequested();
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
