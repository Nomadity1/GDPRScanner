using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Storage;
using GDPRScanner.Infrastructure.Workers;
using GDPRScanner.Infrastructure.Tests.TestDoubles;
using GDPRScanner.Shared.Enums;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GDPRScanner.Infrastructure.Tests;

public class ScanWorkerTests
{
    [Fact]
    public async Task ScanWorker_WhenJobStarts_ChangesStatusToRunning()
    {
        // Arrange: create isolated dependencies for this test.
        var queue = new InMemoryScanQueue();
        var store = new InMemoryScanStateStore();
        var scanner = new ControlledWebsiteScanner();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(store);
        services.AddSingleton<IWebsiteScanner>(scanner);
        services.AddSingleton<ScanWorker>();

        await using var provider = services.BuildServiceProvider();

        var worker = provider.GetRequiredService<ScanWorker>();
        var scanId = Guid.NewGuid();

        // Add a scan that is waiting to be processed.
        store.Add(new ScanState
        {
            Id = scanId,
            Url = "https://example.com",
            Status = ScanStatus.Queued,
            CreatedAtUtc = DateTime.UtcNow
        });

        // Confirm the initial state before starting the worker.
        var initialState = store.Get(scanId);
        Assert.NotNull(initialState);
        Assert.Equal(ScanStatus.Queued, initialState.Status);

        await queue.EnqueueAsync(
            new ScanJob(scanId, "https://example.com"));

        try
        {
            // Act: start the actual worker.
            await worker.StartAsync(CancellationToken.None);

            // Wait until the controlled scanner has been called.
            // The timeout prevents the test from waiting indefinitely.
            await scanner.Started.WaitAsync(TimeSpan.FromSeconds(5));

            // Assert: the worker has changed the stored status.
            var currentState = store.Get(scanId);

            Assert.NotNull(currentState);
            Assert.Equal(ScanStatus.Running, currentState.Status);
            Assert.Null(currentState.ErrorMessage);
        }
        finally
        {
            // Stop the worker even if an assertion fails.
            using var stopTimeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(5));

            await worker.StopAsync(stopTimeout.Token);
        }
    }

    [Fact]
    public async Task ScanWorker_WhenScanSucceeds_ChangesStatusToCompleted()
    {
        // Arrange: create isolated dependencies for this test.
        var queue = new InMemoryScanQueue();
        var store = new InMemoryScanStateStore();
        var scanner = new ControlledWebsiteScanner();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(store);
        services.AddSingleton<IWebsiteScanner>(scanner);
        services.AddSingleton<ScanWorker>();

        await using var provider = services.BuildServiceProvider();

        var worker = provider.GetRequiredService<ScanWorker>();
        var scanId = Guid.NewGuid();

        store.Add(new ScanState
        {
            Id = scanId,
            Url = "https://example.com",
            Status = ScanStatus.Queued,
            CreatedAtUtc = DateTime.UtcNow
        });

        await queue.EnqueueAsync(
            new ScanJob(scanId, "https://example.com"));

        try
        {
            await worker.StartAsync(CancellationToken.None);

            // Wait until scanning has started.
            await scanner.Started.WaitAsync(TimeSpan.FromSeconds(5));

            var runningState = store.Get(scanId);
            Assert.NotNull(runningState);
            Assert.Equal(ScanStatus.Running, runningState.Status);

            // Act: allow the controlled scanner to finish successfully.
            scanner.Complete();

            // Wait for the worker to save the final status.
            // Completing the scanner does not update the store immediately.
            using var waitTimeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(5));

            while (store.Get(scanId)?.Status != ScanStatus.Completed)
            {
                await Task.Delay(10, waitTimeout.Token);
            }

            // Assert: verify the saved final state.
            var completedState = store.Get(scanId);

            Assert.NotNull(completedState);
            Assert.Equal(ScanStatus.Completed, completedState.Status);
            Assert.Null(completedState.ErrorMessage);
        }
        finally
        {
            // Stop the worker even if the test fails.
            using var stopTimeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(5));

            await worker.StopAsync(stopTimeout.Token);
        }
    }

    [Fact]
    public async Task ScanWorker_WhenScanFails_ChangesStatusToFailed()
    {
        // Arrange: create isolated dependencies for this test.
        var queue = new InMemoryScanQueue();
        var store = new InMemoryScanStateStore();
        var scanner = new ControlledWebsiteScanner();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(store);
        services.AddSingleton<IWebsiteScanner>(scanner);
        services.AddSingleton<ScanWorker>();

        await using var provider = services.BuildServiceProvider();

        var worker = provider.GetRequiredService<ScanWorker>();
        var scanId = Guid.NewGuid();

        store.Add(new ScanState
        {
            Id = scanId,
            Url = "https://example.com",
            Status = ScanStatus.Queued,
            CreatedAtUtc = DateTime.UtcNow
        });

        await queue.EnqueueAsync(
            new ScanJob(scanId, "https://example.com"));

        try
        {
            await worker.StartAsync(CancellationToken.None);

            // Wait until scanning has started.
            await scanner.Started.WaitAsync(TimeSpan.FromSeconds(5));

            var runningState = store.Get(scanId);
            Assert.NotNull(runningState);
            Assert.Equal(ScanStatus.Running, runningState.Status);

            // Act: simulate a failure inside the scanner.
            scanner.Fail();

            // Wait for the worker to save the failed status.
            using var waitTimeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(5));

            while (store.Get(scanId)?.Status != ScanStatus.Failed)
            {
                await Task.Delay(10, waitTimeout.Token);
            }

            // Assert: verify the status and the user-friendly message.
            var failedState = store.Get(scanId);

            Assert.NotNull(failedState);
            Assert.Equal(ScanStatus.Failed, failedState.Status);
            Assert.Equal(
                "The scan could not be completed.",
                failedState.ErrorMessage);

            // Internal exception details must not be exposed to the user.
            Assert.DoesNotContain(
                "Simulated scanner failure",
                failedState.ErrorMessage!);
        }
        finally
        {
            // Stop the worker even if the test fails.
            using var stopTimeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(5));

            await worker.StopAsync(stopTimeout.Token);
        }
    }
}