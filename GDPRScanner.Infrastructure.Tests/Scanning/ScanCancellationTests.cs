using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Services.Scanning;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Storage.Scanning;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

public class ScanCancellationTests
{
    [Fact]
    public async Task CancelQueued_FreesFullQueueSlot_PreservesRemainingOrder_AndCannotStart()
    {
        var states = new InMemoryScanStateStore();
        var queue = new InMemoryScanQueue();
        var cancellation = new ScanCancellationService(states, queue);
        var ids = Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var id in ids)
        {
            states.Add(new ScanState { Id = id, Url = "https://example.com", Status = ScanStatus.Queued });
            await queue.EnqueueAsync(new ScanJob(id, "https://example.com"));
        }
        var replacement = new ScanJob(Guid.NewGuid(), "https://example.com");
        Assert.Throws<InvalidOperationException>(() => queue.EnqueueAsync(replacement));
        Assert.Equal(ScanStatus.Cancelled, cancellation.RequestCancellation(ids[4])!.Status);
        Assert.Null(cancellation.TryStart(ids[4], out _));
        await queue.EnqueueAsync(replacement);
        foreach (var id in ids.Where(id => id != ids[4]).Append(replacement.ScanId))
            Assert.Equal(id, (await queue.DequeueAsync()).ScanId);
        using var emptyTimeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await queue.DequeueAsync(emptyTimeout.Token));
    }

    [Fact]
    public async Task CancelAfterDequeue_BeforeStartup_StillPreventsStartup()
    {
        var states = new InMemoryScanStateStore();
        var queue = new InMemoryScanQueue();
        var cancellation = new ScanCancellationService(states, queue);
        var id = Guid.NewGuid();
        states.Add(new ScanState { Id = id, Status = ScanStatus.Queued });
        await queue.EnqueueAsync(new ScanJob(id, "https://example.com"));
        await queue.DequeueAsync();
        Assert.Equal(ScanStatus.Cancelled, cancellation.RequestCancellation(id)!.Status);
        Assert.Null(cancellation.TryStart(id, out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelRacingCompletion_OnlyReportsCancelledWhenCleanupIsSafe(bool cleanupFailed)
    {
        var states = new InMemoryScanStateStore();
        var cancellation = new ScanCancellationService(states, new InMemoryScanQueue());
        var id = Guid.NewGuid();
        states.Add(new ScanState { Id = id, Status = ScanStatus.Queued });
        var workerState = cancellation.TryStart(id, out var token)!;
        Assert.Equal(ScanStatus.Cancelling, cancellation.RequestCancellation(id)!.Status);
        Assert.True(token.IsCancellationRequested);
        workerState.Status = cleanupFailed ? ScanStatus.Failed : ScanStatus.Completed;
        workerState.ErrorMessage = cleanupFailed ? "Browser cleanup failed." : null;
        cancellation.Finish(workerState, cleanupFailed);
        var expected = cleanupFailed ? ScanStatus.Failed : ScanStatus.Cancelled;
        Assert.Equal(expected, states.Get(id)!.Status);
        Assert.Equal(expected, cancellation.RequestCancellation(id)!.Status);
    }

    [Fact]
    public async Task CancellationCallbacks_DoNotBlockTheRequestOrHoldTheStateLock()
    {
        var states = new InMemoryScanStateStore();
        var cancellation = new ScanCancellationService(states, new InMemoryScanQueue());
        var id = Guid.NewGuid();
        states.Add(new ScanState { Id = id, Status = ScanStatus.Queued });
        var workerState = cancellation.TryStart(id, out var token)!;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = token.Register(() =>
        {
            entered.TrySetResult();
            release.Task.GetAwaiter().GetResult();
        });
        try
        {
            Assert.Equal(ScanStatus.Cancelling, cancellation.RequestCancellation(id)!.Status);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            // Completion must remain possible even while a cancellation callback is blocked.
            await Task.Run(() => cancellation.Finish(workerState, false)).WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(ScanStatus.Cancelled, states.Get(id)!.Status);
        }
        finally { release.TrySetResult(); }
    }

    [Fact]
    public void CompletionRacingCancellation_KeepsAlreadyCompletedResult()
    {
        var states = new InMemoryScanStateStore();
        var cancellation = new ScanCancellationService(states, new InMemoryScanQueue());
        var id = Guid.NewGuid();
        states.Add(new ScanState { Id = id, Status = ScanStatus.Queued });
        var workerState = cancellation.TryStart(id, out _)!;
        workerState.Status = ScanStatus.Completed;
        cancellation.Finish(workerState, false);
        Assert.Equal(ScanStatus.Completed, cancellation.RequestCancellation(id)!.Status);
    }
}
