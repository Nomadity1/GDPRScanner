using System.ComponentModel;
using GDPRScanner.Application.Abstractions;
using GDPRScanner.Shared.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GDPRScanner.Infrastructure.Workers;

public class ScanWorker : BackgroundService
{
    private readonly IScanQueue _scanQueue;
    private readonly IScanStateStore _scanStateStore;
    private readonly IServiceScopeFactory _scopeFactory; // Built in function from Microsoft.Extensions.DependencyInjection
    private readonly ILogger<ScanWorker> _logger; // Built in function from Microsoft.Extensions.Logging

    public ScanWorker(
        IScanQueue scanQueue,
        IScanStateStore scanStateStore,
        IServiceScopeFactory scopeFactory,
        ILogger<ScanWorker> logger)
    {
        _scanQueue = scanQueue;
        _scanStateStore = scanStateStore;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    // Task to execute the worker
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        try
        {
            // Continue until cancelled 
            while (!stoppingToken.IsCancellationRequested)
            {
                // Wait if the queue is empty
                var job = await _scanQueue.DequeueAsync(stoppingToken);

                // Get state that ScanService previously saved
                var state = _scanStateStore.Get(job.ScanId);

                // State fallback
                if (state is null)
                {
                    _logger.LogWarning(
                        "Scan state was not found for {ScanId}.",
                        job.ScanId);

                    // Go to next
                    continue;
                }

                // Scanning starts here 
                state.Status = ScanStatus.Running;
                state.ErrorMessage = null;
                _scanStateStore.Update(state);

                // Cancel if application is shutdown
                // Cancel if job time limit is reached
                using var timeoutCts =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        stoppingToken);

                // Example limit for the first prototype (60 seconds)
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(60));

                try
                {
                    // Create a separate scope (= lifetime) for this job
                    await using var scope =
                        _scopeFactory.CreateAsyncScope();

                    // Get the scanner service from the scope
                    var scanner = scope.ServiceProvider
                        .GetRequiredService<IWebsiteScanner>();

                    // Wait until the scan is done
                    // ...then get next job to scan
                    await scanner.ScanAsync(
                        job.Url,
                        timeoutCts.Token);

                    // Do not mark the job as successful if cancellation
                    // has already been requested when the scanner returns
                    timeoutCts.Token.ThrowIfCancellationRequested();

                    state.Status = ScanStatus.Completed;
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    // The application is about to turn off
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage =
                        "The scan was interrupted because the service stopped.";
                }
                catch (OperationCanceledException)
                    when (timeoutCts.IsCancellationRequested)
                {
                    // Scan exceeded time limit
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage =
                        "The scan exceeded the time limit.";
                }
                catch (Exception ex)
                {
                    // An error cannot start next job
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage =
                        "The scan could not be completed.";

                    // Logging technical details - will not be passed on to user
                    _logger.LogError(
                        ex,
                        "Scan {ScanId} failed.",
                        job.ScanId);
                }
                finally
                {
                    // Save final status irrespective of how/why scanning was ended
                    _scanStateStore.Update(state);
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal closure when the worker is waiting for next job
        }
    }
}