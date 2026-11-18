using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Abstractions.ThirdParties;
using GDPRScanner.Application.Analysis;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Services.ThirdParties;

using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.PrivacyPolicies;

using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Storage.Consent;
using GDPRScanner.Infrastructure.Storage.Cookies;
using GDPRScanner.Infrastructure.Storage.Findings;
using GDPRScanner.Infrastructure.Storage.Network;
using GDPRScanner.Infrastructure.Storage.PrivacyPolicy;
using GDPRScanner.Infrastructure.Storage.Scanning;
using GDPRScanner.Infrastructure.Storage.ThirdParties;
using GDPRScanner.Infrastructure.Tests.TestDoubles;
using GDPRScanner.Infrastructure.Tests.TestSupport;
using GDPRScanner.Infrastructure.Workers;

using GDPRScanner.Shared.Enums;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

// Verify that a timed-out job cannot overlap the next job, and unsafe cleanup stops the host.
public class ScanWorkerRecoveryTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    // Both timeout and user cancellation must wait for cleanup before another job starts.
    public async Task Cancellation_ContinuesOnlyAfterCleanup_OtherwiseStopsApplication(bool stuck, bool userCancelled)
    {
        var queue = new InMemoryScanQueue();
        var states = new InMemoryScanStateStore();
        var cancellation = new GDPRScanner.Application.Services.Scanning.ScanCancellationService(states, queue);
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scanBudget = TimeSpan.FromSeconds(60);
        var cleanupGrace = TimeSpan.FromSeconds(15);
        var scanDeadline = new TaskCompletionSource<Action>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanupDeadline = new TaskCompletionSource<Action>(TaskCreationOptions.RunContinuationsAsynchronously);
        var timeProvider = new Mock<TimeProvider>();
        // Trigger the deadlines only after the scanner has reached the phase under test.
        timeProvider.Setup(clock => clock.CreateTimer(
                It.IsAny<TimerCallback>(), It.IsAny<object?>(), It.IsAny<TimeSpan>(), Timeout.InfiniteTimeSpan))
            .Returns((TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan _) =>
            {
                var deadline = dueTime == scanBudget ? scanDeadline : cleanupDeadline;
                deadline.TrySetResult(() => callback(state));
                return Mock.Of<ITimer>();
            });
        var lifetime = new Mock<IHostApplicationLifetime>();
        var scanner = new Mock<IWebsiteScanner>();
        var firstId = Guid.NewGuid();
        var nextId = Guid.NewGuid();
        var cleanupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // The test controls this gate to simulate cleanup that finishes or remains blocked.
        var releaseCleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanupFinished = false;
        var nextStarted = false;
        scanner.Setup(x => x.ScanAsync(firstId, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid id, string url, CancellationToken token) =>
            {
                firstStarted.TrySetResult();
                try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
                finally
                {
                    cleanupEntered.TrySetResult();
                    await releaseCleanup.Task;
                    cleanupFinished = true;
                }
                return Result(id, url);
            });
        scanner.Setup(x => x.ScanAsync(nextId, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, string url, CancellationToken _) =>
            {
                // Starting the second scan before the first finishes cleanup would recreate the original problem.
                Assert.True(cleanupFinished, "Next job must not overlap previous cleanup.");
                nextStarted = true;
                return Task.FromResult(Result(id, url));
            });
        var services = new ServiceCollection();
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
        services.AddLogging();
        services.AddSingleton<IWebsiteScanner>(scanner.Object);
        services.AddSingleton<IPrivacyPolicyLocator, TestPrivacyPolicyLocator>();
        services.AddSingleton<IPrivacyPolicyFetcher, TestPrivacyPolicyFetcher>();
        services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
        services.AddScoped<PrivacyPolicyService>();
        services.AddScoped<PrivacyPolicyRulesEngine>();
        services.AddFormServices();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddSingleton<IPrivacyPolicyStore, InMemoryPrivacyPolicyStore>();
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        services.AddSingleton<INetworkObservationStore, InMemoryNetworkObservationStore>();
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddScoped<RejectComparisonService>();
        services.AddScoped<AcceptComparisonService>();

        await using var provider = services.BuildServiceProvider();
        using var worker = new ScanWorker(queue, states, provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ScanWorker>.Instance, new NoOpScanStatusNotifier(),
            scanBudget, cleanupGrace, lifetime.Object, cancellation, timeProvider.Object);
        foreach (var id in new[] { firstId, nextId })
        {
            states.Add(new ScanState { Id = id, Url = "https://example.com", Status = ScanStatus.Queued });
            await queue.EnqueueAsync(new ScanJob(id, "https://example.com"));
        }
        try
        {
            await worker.StartAsync(CancellationToken.None);
            await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
            if (userCancelled)
                Assert.Equal(ScanStatus.Cancelling, cancellation.RequestCancellation(firstId)!.Status);
            else
                (await scanDeadline.Task.WaitAsync(TimeSpan.FromSeconds(3)))();

            await cleanupEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var expireCleanup = await cleanupDeadline.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.False(nextStarted);
            Assert.Equal(ScanStatus.Queued, states.Get(nextId)!.Status);
            if (stuck)
                expireCleanup();
            else
                releaseCleanup.TrySetResult();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var finalStatus = userCancelled && !stuck ? ScanStatus.Cancelled : ScanStatus.Failed;
            while (states.Get(firstId)!.Status != finalStatus ||
                (!stuck && states.Get(nextId)!.Status != ScanStatus.Completed) ||
                (stuck && !worker.ExecuteTask!.IsCompleted))
                await Task.Delay(10, deadline.Token);
            if (stuck)
            {
                Assert.False(nextStarted);
                lifetime.Verify(x => x.StopApplication(), Times.Once);
                Assert.Contains("cleanup", states.Get(firstId)!.ErrorMessage);
            }
            else
            {
                Assert.True(cleanupFinished);
                Assert.True(nextStarted);
                if (userCancelled) Assert.Null(states.Get(firstId)!.ErrorMessage);
                else Assert.Equal("The scan exceeded the time limit.", states.Get(firstId)!.ErrorMessage);
                lifetime.Verify(x => x.StopApplication(), Times.Never);
            }
        }
        finally
        {
            releaseCleanup.TrySetResult();
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await worker.StopAsync(stop.Token);
        }
    }

    private static WebsiteScanResult Result(Guid id, string url) => new()
    {
        ScanId = id, SourcePageUrl = url,
        PrivacyPolicyObservation = new PrivacyPolicyObservation(PolicyDetectionStatus.NotDetected, true)
        { ScanId = id, SourcePageUrl = url }
    };
}
