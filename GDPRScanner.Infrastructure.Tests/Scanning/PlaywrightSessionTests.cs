using GDPRScanner.Infrastructure.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

// Check browser/driver cleanup without launching Chromium, including deliberately stuck operations.
public class PlaywrightSessionTests
{
    // Supply fake browser objects so each test controls when startup and cleanup complete.
    private static (Mock<IPlaywright> Driver, Mock<IBrowser> Browser) Session()
    {
        var driver = new Mock<IPlaywright>();
        var browser = new Mock<IBrowser>();
        var type = new Mock<IBrowserType>();
        driver.SetupGet(x => x.Chromium).Returns(type.Object);
        type.Setup(x => x.LaunchAsync(It.IsAny<BrowserTypeLaunchOptions>())).ReturnsAsync(browser.Object);
        browser.Setup(x => x.CloseAsync(It.IsAny<BrowserCloseOptions>())).Returns(Task.CompletedTask);
        return (driver, browser);
    }

    [Fact]
    // A successful scan must release both the browser and the Playwright driver.
    public async Task Success_ClosesBrowserAndDriver()
    {
        var (driver, browser) = Session();
        Assert.Equal(42, await PlaywrightSession.RunAsync(
            () => Task.FromResult(driver.Object), _ => Task.FromResult(42),
            NullLogger.Instance, Guid.NewGuid(), CancellationToken.None));
        browser.Verify(x => x.CloseAsync(It.IsAny<BrowserCloseOptions>()), Times.Once);
        driver.Verify(x => x.Dispose(), Times.Once);
    }

    [Fact]
    // Simulate page work that only finishes after its browser is closed.
    public async Task Cancellation_ClosesBrowserBeforeWaitingForStuckContextWork()
    {
        var (driver, browser) = Session();
        var work = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        browser.Setup(x => x.CloseAsync(It.IsAny<BrowserCloseOptions>())).Returns(() =>
        {
            work.TrySetException(new InvalidOperationException("Pending page/context closed"));
            return Task.CompletedTask;
        });
        using var cts = new CancellationTokenSource();
        var run = PlaywrightSession.RunAsync(() => Task.FromResult(driver.Object), _ =>
        {
            started.SetResult();
            return work.Task;
        }, NullLogger.Instance, Guid.NewGuid(), cts.Token, TimeSpan.FromSeconds(1));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(TimeSpan.FromSeconds(2)));
        Assert.True(work.Task.IsCompleted);
        driver.Verify(x => x.Dispose(), Times.Once);
    }

    [Fact]
    // A browser that never finishes closing must produce a cleanup failure within the test budget.
    public async Task StuckBrowserClose_StopsWithinBudget_AndDisposesDriver()
    {
        var (driver, browser) = Session();
        var close = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposeCalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); // ADDED AS RECOMMENDED BY AGENT

        browser.Setup(x => x.CloseAsync(It.IsAny<BrowserCloseOptions>())).Returns(close.Task);
        driver.Setup(x => x.Dispose()).Callback(() => disposeCalled.TrySetResult()); // ADDED AS RECOMMENDED BY AGENT
        
        try
        {
            await Assert.ThrowsAsync<ScanCleanupException>(() => PlaywrightSession.RunAsync(
                () => Task.FromResult(driver.Object), _ => Task.FromResult(42),
                NullLogger.Instance, Guid.NewGuid(), CancellationToken.None, TimeSpan.FromMilliseconds(100))
                .WaitAsync(TimeSpan.FromSeconds(3)));

            await disposeCalled.Task.WaitAsync(TimeSpan.FromSeconds(3)); // ADDED AS RECOMMENDED BY AGENT
            driver.Verify(x => x.Dispose(), Times.Once);
        }
        finally { close.TrySetResult(); }
    }

    [Fact]
    // Browser closure alone is insufficient if the scan task is still running.
    public async Task StuckOperationAfterBrowserClosure_IsReportedAsCleanupFailure()
    {
        var (driver, _) = Session();
        var work = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cts = new CancellationTokenSource();
        var run = PlaywrightSession.RunAsync(() => Task.FromResult(driver.Object), _ => work.Task,
            NullLogger.Instance, Guid.NewGuid(), cts.Token, TimeSpan.FromMilliseconds(100));
        cts.Cancel();
        try
        {
            await Assert.ThrowsAsync<ScanCleanupException>(() => run.WaitAsync(TimeSpan.FromSeconds(3)));
        }
        finally { work.TrySetResult(42); }
    }

    [Theory]
    [InlineData(false, LogLevel.Warning)]
    [InlineData(true, LogLevel.Information)]
    public async Task BrowserDisconnect_DistinguishesUnexpectedExitFromOwnedCleanup(bool duringCleanup, LogLevel expectedLevel)
    {
        var (driver, browser) = Session();
        var logger = new LifecycleTestLogger();
        var id = Guid.NewGuid();
        if (duringCleanup)
            browser.Setup(x => x.CloseAsync(It.IsAny<BrowserCloseOptions>())).Returns(() =>
            {
                browser.Raise(x => x.Disconnected += null, browser.Object, browser.Object);
                return Task.CompletedTask;
            });
        await PlaywrightSession.RunAsync(() => Task.FromResult(driver.Object), _ =>
        {
            if (!duringCleanup) browser.Raise(x => x.Disconnected += null, browser.Object, browser.Object);
            return Task.FromResult(42);
        }, logger, id, CancellationToken.None);
        var entry = Assert.Single(logger.Entries, x => x.Message.Contains("browser disconnected."));
        Assert.Equal(expectedLevel, entry.Level);
        Assert.Contains(id.ToString(), entry.Message);
        Assert.Contains($"Expected={duringCleanup}", entry.Message);
        var count = logger.Entries.Count;
        browser.Raise(x => x.Disconnected += null, browser.Object, browser.Object);
        Assert.Equal(count, logger.Entries.Count);
    }

    [Fact]
    public async Task TargetClosed_LogsConnectionStateBeforeCleanup_AndPreservesOriginalException()
    {
        var (driver, browser) = Session();
        browser.SetupGet(x => x.IsConnected).Returns(true);
        var logger = new LifecycleTestLogger();
        var failure = new PlaywrightException("Target page, context or browser has been closed");
        var result = await Assert.ThrowsAsync<PlaywrightException>(() => PlaywrightSession.RunAsync(
            () => Task.FromResult(driver.Object), _ => Task.FromException<int>(failure),
            logger, Guid.NewGuid(), CancellationToken.None));
        Assert.Same(failure, result);
        var entry = Assert.Single(logger.Entries, x => x.Message.Contains("Playwright operation failed before session cleanup"));
        Assert.Contains("BrowserConnected=True", entry.Message);
        Assert.Contains("CancellationRequested=False", entry.Message);
        browser.Verify(x => x.CloseAsync(It.IsAny<BrowserCloseOptions>()), Times.Once);
        driver.Verify(x => x.Dispose(), Times.Once);
    }
}
