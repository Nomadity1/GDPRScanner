using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Services.Scanning;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Infrastructure.Diagnostics;
using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Storage.Scanning;
using GDPRScanner.Shared.Enums;
using GDPRScanner.Shared.Responses.Scanning;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

public class ScanProgressTests
{
    [Fact]
    public async Task Progress_PreservesStartTimeAndIncreasesRevision_AndStopsAfterCompletion()
    {
        var states = new InMemoryScanStateStore();
        var control = new ScanCancellationService(states, new InMemoryScanQueue());
        var id = Guid.NewGuid();
        states.Add(new ScanState { Id = id, Status = ScanStatus.Queued });
        var workerState = control.TryStart(id, out _)!;
        var notifier = new Mock<IScanStatusNotifier>();
        var reporter = new ScanProgressReporter(control, notifier.Object, NullLogger<ScanProgressReporter>.Instance);
        reporter.Initialize(id);
        await reporter.ReportAsync(ScanPhase.Baseline);
        var baseline = states.Get(id)!;
        await reporter.ReportAsync(ScanPhase.Reject);
        var reject = states.Get(id)!;
        Assert.Equal(ScanPhase.Reject, reject.Phase);
        Assert.True(reject.Revision > baseline.Revision);
        Assert.Equal(workerState.StartedAtUtc, reject.StartedAtUtc);
        workerState.Status = ScanStatus.Completed;
        control.Finish(workerState, false);
        var completed = states.Get(id)!;
        Assert.Null(completed.Phase);
        Assert.NotNull(completed.CompletedAtUtc);
        Assert.True(completed.Revision > reject.Revision);
        var finalDuration = new ScanStatusResponse { StartedAtUtc = completed.StartedAtUtc, CompletedAtUtc = completed.CompletedAtUtc };
        var elapsed = finalDuration.ElapsedSeconds;
        await reporter.ReportAsync(ScanPhase.Accept);
        Assert.Equal(completed.Revision, states.Get(id)!.Revision);
        Assert.Equal(elapsed, finalDuration.ElapsedSeconds);
        notifier.Verify(x => x.NotifyStatusChangedAsync(id, ScanStatus.Running, null, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task ProgressDuringCancellation_OnlyAllowsBrowserCleanup()
    {
        var states = new InMemoryScanStateStore();
        var control = new ScanCancellationService(states, new InMemoryScanQueue());
        var id = Guid.NewGuid();
        states.Add(new ScanState { Id = id, Status = ScanStatus.Queued });
        var worker = control.TryStart(id, out _)!;
        var reporter = new ScanProgressReporter(control, new Mock<IScanStatusNotifier>().Object, NullLogger<ScanProgressReporter>.Instance);
        reporter.Initialize(id);
        control.RequestCancellation(id);
        await reporter.ReportAsync(ScanPhase.Accept);
        Assert.NotEqual(ScanPhase.Accept, states.Get(id)!.Phase);
        await reporter.ReportAsync(ScanPhase.ClosingBrowser);
        Assert.Equal(ScanStatus.Cancelling, states.Get(id)!.Status);
        Assert.Equal(ScanPhase.ClosingBrowser, states.Get(id)!.Phase);
        control.Finish(worker, false);
        Assert.Equal(ScanStatus.Cancelled, states.Get(id)!.Status);
        Assert.Null(states.Get(id)!.Phase);
    }

    [Fact]
    public async Task ReportersForSeparateJobs_DoNotMixPolicyProgressBetweenScans()
    {
        var states = new InMemoryScanStateStore();
        var control = new ScanCancellationService(states, new InMemoryScanQueue());
        var notifier = new Mock<IScanStatusNotifier>();
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var workers = ids.Select(id =>
        {
            states.Add(new ScanState { Id = id, Status = ScanStatus.Queued });
            return control.TryStart(id, out _)!;
        }).ToArray();
        var reporters = ids.Select(id =>
        {
            var reporter = new ScanProgressReporter(control, notifier.Object, NullLogger<ScanProgressReporter>.Instance);
            reporter.Initialize(id);
            return reporter;
        }).ToArray();
        await Task.WhenAll(reporters[0].ReportAsync(ScanPhase.RetrievingPolicy), reporters[1].ReportAsync(ScanPhase.Reject));
        Assert.Equal(ScanPhase.RetrievingPolicy, states.Get(ids[0])!.Phase);
        Assert.Equal(ScanPhase.Reject, states.Get(ids[1])!.Phase);
        foreach (var worker in workers) { worker.Status = ScanStatus.Completed; control.Finish(worker, false); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LiveDeliveryFailure_DoesNotFailScanOrBlockCleanup(bool stuckDelivery)
    {
        var states = new InMemoryScanStateStore();
        var control = new ScanCancellationService(states, new InMemoryScanQueue());
        var id = Guid.NewGuid();
        states.Add(new ScanState { Id = id, Status = ScanStatus.Queued });
        var worker = control.TryStart(id, out _)!;
        var delivery = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var notifier = new Mock<IScanStatusNotifier>();
        notifier.Setup(x => x.NotifyStatusChangedAsync(It.IsAny<Guid>(), It.IsAny<ScanStatus>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Returns(stuckDelivery ? delivery.Task : Task.FromException(new InvalidOperationException("Disconnected")));
        var reporter = new ScanProgressReporter(control, notifier.Object, NullLogger<ScanProgressReporter>.Instance);
        reporter.Initialize(id);
        try
        {
            await reporter.ReportAsync(ScanPhase.ClosingBrowser).WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(ScanStatus.Running, states.Get(id)!.Status);
            Assert.Equal(ScanPhase.ClosingBrowser, states.Get(id)!.Phase);
        }
        finally { delivery.TrySetResult(); worker.Status = ScanStatus.Completed; control.Finish(worker, false); }
    }
}
