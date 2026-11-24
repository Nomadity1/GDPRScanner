// Provides Stopwatch for measuring how long scans and scan steps take.
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Infrastructure.Diagnostics;

internal static class PlaywrightSession
{
    internal static readonly TimeSpan CleanupBudget = TimeSpan.FromSeconds(10);

    internal static async Task<T> RunAsync<T>(
        Func<Task<IPlaywright>> create,
        Func<IBrowser, Task<T>> operation,
        ILogger logger, Guid scanId, CancellationToken token,
        TimeSpan? cleanupBudget = null, IScanProgressReporter? progress = null,
        ScanPhase startupPhase = ScanPhase.StartingBrowser)
    {
        IPlaywright? playwright = null;
        IBrowser? browser = null;
        Task<T>? work = null;
        var sessionTimer = Stopwatch.StartNew();
        var cleanupStarted = 0;
        EventHandler<IBrowser>? disconnectedHandler = null;
        try
        {
            token.ThrowIfCancellationRequested();
            await (progress?.ReportAsync(startupPhase, token) ?? Task.CompletedTask);
            using (new ScanStage(logger, scanId, "Chromium startup"))
            {
                if (OperatingSystem.IsWindows() &&
                    !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WEBSITE_INSTANCE_ID")))
                {
                    var source = Path.Combine(AppContext.BaseDirectory, "ms-playwright");
                    var azureHome = Environment.GetEnvironmentVariable("HOME");
                    if (string.IsNullOrWhiteSpace(azureHome))
                        throw new InvalidOperationException("Azure HOME is unavailable for the packaged browser cache.");
                    var storageDirectory = Path.Combine(azureHome, "data");
                    logger.LogInformation("Scan {ScanId}: preparing Chromium from {BrowserSource} in {StorageDirectory}.",
                        scanId, source, storageDirectory);
                    var browserDirectory = PackagedPlaywrightBrowsers.Prepare(AppContext.BaseDirectory, storageDirectory);
                    Environment.SetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH", browserDirectory);
                    logger.LogInformation("Scan {ScanId}: prepared Chromium in {BrowserDirectory}.", scanId, browserDirectory);
                    token.ThrowIfCancellationRequested();
                }

                // Retain ownership if launch returns after cancellation.
                playwright = await create();
                token.ThrowIfCancellationRequested();
                browser = await playwright.Chromium.LaunchAsync(new()
                {
                    Headless = true,
                    Timeout = 30_000
                });
                disconnectedHandler = (_, _) =>
                {
                    var expected = Volatile.Read(ref cleanupStarted) != 0 || token.IsCancellationRequested;
                    logger.Log(expected ? LogLevel.Information : LogLevel.Warning,
                        "Scan {ScanId}: browser disconnected. Expected={Expected} CleanupStarted={CleanupStarted} " +
                        "CancellationRequested={CancellationRequested} SessionElapsedMs={SessionElapsedMs}",
                        scanId, expected, Volatile.Read(ref cleanupStarted) != 0,
                        token.IsCancellationRequested, sessionTimer.ElapsedMilliseconds);
                };
                browser.Disconnected += disconnectedHandler;
            }
            token.ThrowIfCancellationRequested();
            work = operation(browser);
            return await work.WaitAsync(token);
        }
        catch (PlaywrightException error)
        {
            // Capture connection state before our own cleanup can change it.
            logger.Log(token.IsCancellationRequested ? LogLevel.Information : LogLevel.Warning, error,
                "Scan {ScanId}: Playwright operation failed before session cleanup. BrowserConnected={BrowserConnected} " +
                "CancellationRequested={CancellationRequested} SessionElapsedMs={SessionElapsedMs}",
                scanId, browser?.IsConnected, token.IsCancellationRequested, sessionTimer.ElapsedMilliseconds);
            throw;
        }
        finally
        {
            Interlocked.Exchange(ref cleanupStarted, 1);
            // Report cleanup even when the scan's own cancellation token has already been cancelled.
            await (progress?.ReportAsync(ScanPhase.ClosingBrowser) ?? Task.CompletedTask);
            using var stage = new ScanStage(logger, scanId, "Browser cleanup");
            var timer = Stopwatch.StartNew();
            var budget = cleanupBudget ?? CleanupBudget;
            Exception? failure = null;
            Task? close = null;
            Task? dispose = null;
            TimeSpan Remaining() => budget - timer.Elapsed > TimeSpan.Zero
                ? budget - timer.Elapsed : TimeSpan.FromMilliseconds(1);
            try
            {
                if (browser is not null)
                {
                    // Close the owned browser, even if a context is stuck disposing.
                    logger.LogInformation("Scan {ScanId}: requesting browser close. BrowserConnected={BrowserConnected}",
                        scanId, browser.IsConnected);
                    close = browser.CloseAsync(new() { Reason = "Scan finished or cancelled." });
                    await close.WaitAsync(Remaining());
                    logger.LogInformation("Scan {ScanId}: browser close completed after {ElapsedMs} ms.", scanId, timer.ElapsedMilliseconds);
                }
            }
            catch (Exception error)
            {
                failure = error;
                logger.LogWarning(error, "Scan {ScanId}: browser close failed or timed out.", scanId);
            }
            try
            {
                if (playwright is not null)
                {
                    // Dispose closes the driver transport and can block; bound that too.
                    logger.LogInformation("Scan {ScanId}: disposing Playwright driver.", scanId);
                    dispose = Task.Run(playwright.Dispose);
                    await dispose.WaitAsync(Remaining());
                    logger.LogInformation("Scan {ScanId}: Playwright driver disposal completed after {ElapsedMs} ms.", scanId, timer.ElapsedMilliseconds);
                }
                if (work is not null)
                {
                    if (!work.IsCompleted)
                        logger.LogInformation("Scan {ScanId}: waiting for pending scan work after browser close.", scanId);
                    try { await work.WaitAsync(Remaining()); }
                    catch when (work.IsCompleted) { /* Expected after browser closure. */ }
                }
            }
            catch (Exception error) { failure ??= error; }

            // Observe late failures. Do not let the worker continue with unfinished work.
            Observe(close);
            Observe(dispose);
            Observe(work);
            if (browser is not null && disconnectedHandler is not null)
                browser.Disconnected -= disconnectedHandler;
            if (failure is not null)
                throw new ScanCleanupException("Browser cleanup could not be confirmed within its budget.", failure);
        }
    }

    private static void Observe(Task? task)
    {
        if (task is null) return;
        _ = task.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}