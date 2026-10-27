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
        try
        {
            token.ThrowIfCancellationRequested();
            await (progress?.ReportAsync(startupPhase, token) ?? Task.CompletedTask);
            using (new ScanStage(logger, scanId, "Chromium startup"))
            {
                // Retain ownership if launch returns after cancellation.
                playwright = await create();
                token.ThrowIfCancellationRequested();
                browser = await playwright.Chromium.LaunchAsync(new()
                {
                    Headless = true,
                    Timeout = 30_000
                });
            }
            token.ThrowIfCancellationRequested();
            work = operation(browser);
            return await work.WaitAsync(token);
        }
        finally
        {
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
                    close = browser.CloseAsync(new() { Reason = "Scan finished or cancelled." });
                    await close.WaitAsync(Remaining());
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
                    dispose = Task.Run(playwright.Dispose);
                    await dispose.WaitAsync(Remaining());
                }
                if (work is not null)
                {
                    try { await work.WaitAsync(Remaining()); }
                    catch when (work.IsCompleted) { /* Expected after browser closure. */ }
                }
            }
            catch (Exception error) { failure ??= error; }

            // Observe late failures. Do not let the worker continue with unfinished work.
            Observe(close);
            Observe(dispose);
            Observe(work);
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