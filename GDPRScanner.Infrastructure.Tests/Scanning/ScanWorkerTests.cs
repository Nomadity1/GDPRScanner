using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Analysis;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.PrivacyPolicy;

using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;

using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Storage.Consent;
using GDPRScanner.Infrastructure.Storage.Cookies;
using GDPRScanner.Infrastructure.Storage.Findings;
using GDPRScanner.Infrastructure.Storage.Network;
using GDPRScanner.Infrastructure.Storage.PrivacyPolicy;
using GDPRScanner.Infrastructure.Storage.Scanning;
using GDPRScanner.Infrastructure.Tests.TestDoubles;
using GDPRScanner.Infrastructure.Workers;

using GDPRScanner.Shared.Enums;

using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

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
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddScoped<RejectComparisonService>();
        // Match the observation-store dependencies used by ScanWorker.
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        services.AddSingleton<INetworkObservationStore, InMemoryNetworkObservationStore>();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(store);
        services.AddSingleton<IWebsiteScanner>(scanner);
        services.AddSingleton<IPrivacyPolicyLocator, TestPrivacyPolicyLocator>();
        services.AddSingleton<IPrivacyPolicyFetcher, TestPrivacyPolicyFetcher>();
        services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
        services.AddScoped<PrivacyPolicyService>();
        services.AddScoped<PrivacyPolicyRulesEngine>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddSingleton<IPrivacyPolicyStore, InMemoryPrivacyPolicyStore>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();

        // Keep this test independent of SignalR.
        services.AddSingleton<
            IScanStatusNotifier,
            NoOpScanStatusNotifier>();

        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddScoped<AcceptComparisonService>();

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

        // Verify the initial status.
        var initialState = store.Get(scanId);

        Assert.NotNull(initialState);
        Assert.Equal(ScanStatus.Queued, initialState.Status);

        await queue.EnqueueAsync(
            new ScanJob(scanId, "https://example.com"));

        try
        {
            // Act: start the worker and wait for the scanner to begin.
            await worker.StartAsync(CancellationToken.None);

            await scanner.Started.WaitAsync(
                TimeSpan.FromSeconds(5));

            // Assert: verify that the worker saved the running status.
            var currentState = store.Get(scanId);

            Assert.NotNull(currentState);
            Assert.Equal(ScanStatus.Running, currentState.Status);
            Assert.Null(currentState.ErrorMessage);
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
    public async Task ScanWorker_WhenScanSucceeds_ChangesStatusToCompleted()
    {
        // Arrange: create isolated dependencies for this test.
        var queue = new InMemoryScanQueue();
        var store = new InMemoryScanStateStore();
        var scanner = new ControlledWebsiteScanner();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddScoped<RejectComparisonService>();
        // Match the observation-store dependencies used by ScanWorker.
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        services.AddSingleton<INetworkObservationStore, InMemoryNetworkObservationStore>();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(store);
        services.AddSingleton<IWebsiteScanner>(scanner);
        services.AddSingleton<IPrivacyPolicyLocator, TestPrivacyPolicyLocator>();
        services.AddSingleton<IPrivacyPolicyFetcher, TestPrivacyPolicyFetcher>();
        services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
        services.AddScoped<PrivacyPolicyService>();
        services.AddScoped<PrivacyPolicyRulesEngine>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddSingleton<IPrivacyPolicyStore, InMemoryPrivacyPolicyStore>();
        services.AddSingleton<IScanStatusNotifier, NoOpScanStatusNotifier>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddScoped<AcceptComparisonService>();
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

            // Wait until the scanner starts and verify the running status.
            await scanner.Started.WaitAsync(TimeSpan.FromSeconds(5));

            var runningState = store.Get(scanId);

            Assert.NotNull(runningState);
            Assert.Equal(ScanStatus.Running, runningState.Status);

            // Act: allow the scanner to finish successfully.
            scanner.Complete(new AcceptScanResult
            {
                Status = GDPRScanner.Domain.Enums.Consent.AcceptScenarioStatus.Completed
            });

            // Wait for the worker to save the completed status.
            using var waitTimeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(5));

            while (store.Get(scanId)?.Status != ScanStatus.Completed)
            {
                await Task.Delay(10, waitTimeout.Token);
            }

            // Assert: verify the final status and absence of an error.
            var completedState = store.Get(scanId);

            Assert.NotNull(completedState);
            Assert.Equal(ScanStatus.Completed, completedState.Status);
            Assert.Null(completedState.ErrorMessage);

            // Verify that the Accept result was stored.
            var acceptStore = provider.GetRequiredService<IAcceptResultStore>();
            var savedAccept = await acceptStore.GetAsync(scanId);
            Assert.NotNull(savedAccept);
            Assert.Equal(scanId, savedAccept.ScanId);
            Assert.Equal(GDPRScanner.Domain.Enums.Consent.AcceptScenarioStatus.Completed, savedAccept.Scenario.Status);
            Assert.NotNull(savedAccept.Comparison);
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
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddScoped<RejectComparisonService>();
        // Match the observation-store dependencies used by ScanWorker.
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        services.AddSingleton<INetworkObservationStore, InMemoryNetworkObservationStore>();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(store);
        services.AddSingleton<IWebsiteScanner>(scanner);
        services.AddSingleton<IPrivacyPolicyLocator, TestPrivacyPolicyLocator>();
        services.AddSingleton<IPrivacyPolicyFetcher, TestPrivacyPolicyFetcher>();
        services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
        services.AddScoped<PrivacyPolicyService>();
        services.AddScoped<PrivacyPolicyRulesEngine>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddSingleton<IPrivacyPolicyStore, InMemoryPrivacyPolicyStore>();
        services.AddSingleton<IScanStatusNotifier, NoOpScanStatusNotifier>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddScoped<AcceptComparisonService>();
        services.AddSingleton<ScanWorker>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();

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

            // Wait until scanning starts.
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

            // Assert: verify the final status and user-friendly error.
            var failedState = store.Get(scanId);

            Assert.NotNull(failedState);
            Assert.Equal(ScanStatus.Failed, failedState.Status);
            Assert.Equal(
                "The scan could not be completed.",
                failedState.ErrorMessage);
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
    public async Task ScanWorker_WhenScanSucceeds_PublishesStatusUpdates()
    {
        // Arrange: create isolated dependencies and a recording notifier.
        var queue = new InMemoryScanQueue();
        var store = new InMemoryScanStateStore();
        var scanner = new ControlledWebsiteScanner();
        var notifier = new RecordingScanStatusNotifier();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddScoped<RejectComparisonService>();
        // Match the observation-store dependencies used by ScanWorker.
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        services.AddSingleton<INetworkObservationStore, InMemoryNetworkObservationStore>();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(store);
        services.AddSingleton<IWebsiteScanner>(scanner);
        services.AddSingleton<IPrivacyPolicyLocator, TestPrivacyPolicyLocator>();
        services.AddSingleton<IPrivacyPolicyFetcher, TestPrivacyPolicyFetcher>();
        services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
        services.AddScoped<PrivacyPolicyService>();
        services.AddScoped<PrivacyPolicyRulesEngine>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddSingleton<IPrivacyPolicyStore, InMemoryPrivacyPolicyStore>();
        services.AddSingleton<IScanStatusNotifier>(notifier);
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddScoped<AcceptComparisonService>();
        services.AddSingleton<ScanWorker>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();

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

            // Limit how long the test waits for notifications.
            using var waitTimeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(5));

            // Verify the first notification.
            var running = await notifier.ReadNextAsync(waitTimeout.Token);

            Assert.Equal(scanId, running.ScanId);
            Assert.Equal(ScanStatus.Running, running.Status);
            Assert.Null(running.ErrorMessage);

            // Ensure the scanner has started before completing it.
            await scanner.Started.WaitAsync(waitTimeout.Token);

            // Act: allow the scan to finish successfully.
            scanner.Complete();

            // Verify the next notification.
            var completed = await notifier.ReadNextAsync(waitTimeout.Token);

            Assert.Equal(scanId, completed.ScanId);
            Assert.Equal(ScanStatus.Completed, completed.Status);
            Assert.Null(completed.ErrorMessage);

            // Verify that the final status is also saved in the store.
            var state = store.Get(scanId);

            Assert.NotNull(state);
            Assert.Equal(ScanStatus.Completed, state.Status);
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
    public async Task ScanWorker_WhenNotificationsFail_ScanStillCompletes()
    {
        // Arrange: use a notifier that fails on every notification.
        var queue = new InMemoryScanQueue();
        var store = new InMemoryScanStateStore();
        var scanner = new ControlledWebsiteScanner();
        var notifier = new ThrowingScanStatusNotifier();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddScoped<RejectComparisonService>();
        // Match the observation-store dependencies used by ScanWorker.
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        services.AddSingleton<INetworkObservationStore, InMemoryNetworkObservationStore>();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(store);
        services.AddSingleton<IWebsiteScanner>(scanner);
        services.AddSingleton<IPrivacyPolicyLocator, TestPrivacyPolicyLocator>();
        services.AddSingleton<IPrivacyPolicyFetcher, TestPrivacyPolicyFetcher>();
        services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
        services.AddScoped<PrivacyPolicyService>();
        services.AddScoped<PrivacyPolicyRulesEngine>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddSingleton<IPrivacyPolicyStore, InMemoryPrivacyPolicyStore>();
        services.AddSingleton<IScanStatusNotifier>(notifier);
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddScoped<AcceptComparisonService>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddSingleton<ScanWorker>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();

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

            // The scanner must start even if the Running notification fails.
            await scanner.Started.WaitAsync(TimeSpan.FromSeconds(5));

            var runningState = store.Get(scanId);

            Assert.NotNull(runningState);
            Assert.Equal(ScanStatus.Running, runningState.Status);

            // Act: let the scan finish successfully.
            scanner.Complete();

            // Wait for the worker to save the final status.
            using var waitTimeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(5));

            while (store.Get(scanId)?.Status != ScanStatus.Completed)
            {
                await Task.Delay(10, waitTimeout.Token);
            }

            // Stop and await the worker so its final notification handling
            // has finished before checking the saved outcome.
            await worker.StopAsync(waitTimeout.Token);

            // Assert: notification failures must not change the scan outcome.
            var completedState = store.Get(scanId);

            Assert.NotNull(completedState);
            Assert.Equal(ScanStatus.Completed, completedState.Status);
            Assert.Null(completedState.ErrorMessage);
        }
        finally
        {
            // Ensure cleanup even if the test fails.
            using var stopTimeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(5));

            await worker.StopAsync(stopTimeout.Token);
        }
    }
}
