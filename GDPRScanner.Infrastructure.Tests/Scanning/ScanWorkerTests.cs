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
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Rules.Consent;
using GDPRScanner.Application.Rules.Forms;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Services.ThirdParties;

using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Forms;
using GDPRScanner.Domain.Enums.PrivacyPolicies;

using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Storage.Consent;
using GDPRScanner.Infrastructure.Storage.Cookies;
using GDPRScanner.Infrastructure.Storage.Findings;
using GDPRScanner.Infrastructure.Storage.Forms;
using GDPRScanner.Infrastructure.Storage.Network;
using GDPRScanner.Infrastructure.Storage.PrivacyPolicy;
using GDPRScanner.Infrastructure.Storage.Scanning;
using GDPRScanner.Infrastructure.Storage.ThirdParties;
using GDPRScanner.Infrastructure.Tests.TestDoubles;
using GDPRScanner.Infrastructure.Workers;

using GDPRScanner.Shared.Enums;

using Microsoft.Extensions.DependencyInjection;

using Moq;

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
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
        services.AddLogging();
        AddFormServices(services);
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
        AddFormServices(services);
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();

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
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
        
        AddFormServices(services);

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
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();

        services.AddLogging();
        AddFormServices(services);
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
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();

        services.AddLogging();
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddScoped<RejectComparisonService>();
        // Match the observation-store dependencies used by ScanWorker.
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        AddFormServices(services);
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

    // Integration test for the consent flow 
    // A useful integration test would exercise the real worker,
    // comparison services, analyzer, rules, and in-memory stores,
    // while using a fake scanner so no browser or external website is needed.
    [Fact]
    public async Task ScanWorker_WhenConsentScenariosComplete_AnalyzesAndStoresConsentFindings()
    {
        // Arrange
        // Create queue, state store and fake scanner
        var queue = new InMemoryScanQueue();
        var store = new InMemoryScanStateStore();
        var scanner = new Mock<IWebsiteScanner>();
        var notifier = new RecordingScanStatusNotifier();
        var scanId = Guid.NewGuid();
        const string url = "https://example.com";

        // Forms and fields
        var formField = new FormFieldObservation
        {
            ScanId = scanId,
            FieldName = "email",
            FieldType = "email",
            Category = FormFieldCategory.Email
        };

        var formObservation = new FormObservation
        {
            ScanId = scanId,
            SourcePageUrl = url,
            Action = "/contact",
            Method = "post",
            FieldObservations = [formField]
        };

        var beforeCookie = new CookieObservation("session", "example.com", "/", true, false, "Lax", null, ConsentState.BeforeConsent);
        var rejectCookie = new CookieObservation("session", "example.com", "/", true, false, "Lax", null, ConsentState.Rejected);
        var acceptOnlyCookie = new CookieObservation("analytics", "example.com", "/", true, false, "Lax", null, ConsentState.Accepted);
        var beforeRequest = new NetworkRequestObservation("https://example.com/shared.js", "example.com", "script", ConsentState.BeforeConsent);
        var rejectRequest = new NetworkRequestObservation("https://example.com/shared.js", "example.com", "script", ConsentState.Rejected);
        var acceptOnlyRequest = new NetworkRequestObservation("https://example.com/after-accept.js", "example.com", "script", ConsentState.Accepted);

        var scanResult = new WebsiteScanResult
        {
            ScanId = scanId,
            SourcePageUrl = url,
            FormObservations = [formObservation],
            ConsentObservation = new ConsentObservation
            {
                ScanId = scanId,
                SourcePageUrl = url,
                DetectionStatus = ConsentDetectionStatus.Detected,
                AcceptControlDetected = true,
                RejectControlDetected = true
            },
            PrivacyPolicyObservation = new PrivacyPolicyObservation(PolicyDetectionStatus.NotDetected, true)
            {
                ScanId = scanId,
                SourcePageUrl = url
            },
            CookieObservations = [beforeCookie],
            NetworkRequestObservations = [beforeRequest],
            RejectResult = new RejectScanResult
            {
                Status = RejectScenarioStatus.Completed,
                Cookies = [rejectCookie],
                NetworkRequests = [rejectRequest]
            },
            AcceptResult = new AcceptScanResult
            {
                Status = AcceptScenarioStatus.Completed,
                Cookies = [acceptOnlyCookie],
                NetworkRequests = [acceptOnlyRequest]
            }
        };
        scanner.Setup(value => value.ScanAsync(scanId, url, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scanResult);

        // Register the real services and stores already listed in your draft, plus an InMemoryScanQueue, InMemoryScanStateStore, and RecordingScanStatusNotifier.
        var services = new ServiceCollection();
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
        services.AddLogging();

        // Stores
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        services.AddSingleton<INetworkObservationStore, InMemoryNetworkObservationStore>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(store);

        // Scanner and notifyer 
        services.AddSingleton<IWebsiteScanner>(scanner.Object);
        services.AddSingleton<IScanStatusNotifier>(notifier);

        // Consent rules
        services.AddScoped<IConsentAnalysisRule, CookiesRemainingAfterRejectRule>();
        services.AddScoped<IConsentAnalysisRule, CookiesAddedAfterAcceptBaselineRule>();
        services.AddScoped<IConsentAnalysisRule, CookiesObservedOnlyAfterAcceptRule>();
        services.AddScoped<IConsentAnalysisRule, RequestsRemainingAfterRejectRule>();
        services.AddScoped<IConsentAnalysisRule, RequestsAddedAfterAcceptBaselineRule>();
        services.AddScoped<IConsentAnalysisRule, RequestsObservedOnlyAfterAcceptRule>();

        // Consent analyzer
        services.AddScoped<ConsentAnalyzer>();

        // Privacy Policy
        services.AddSingleton<IPrivacyPolicyLocator, TestPrivacyPolicyLocator>();
        services.AddSingleton<IPrivacyPolicyFetcher, TestPrivacyPolicyFetcher>();
        services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
        services.AddScoped<PrivacyPolicyService>();
        services.AddScoped<PrivacyPolicyRulesEngine>();
        services.AddSingleton<IPrivacyPolicyStore, InMemoryPrivacyPolicyStore>();

        // Local Service for form observations, rules and findings (helper method below)
        AddFormServices(services);

        // The Scan Worker with queue and state storage
        services.AddSingleton<ScanWorker>();

        // Comparison services 
        services.AddScoped<RejectComparisonService>();
        services.AddScoped<AcceptComparisonService>();

        // Add a queued ScanState, enqueue its ScanJob, start the worker, and wait with a timeout for the Completed notification.
        await using var provider = services.BuildServiceProvider();

        var worker = provider.GetRequiredService<ScanWorker>();
        store.Add(new ScanState { Id = scanId, Url = url, Status = ScanStatus.Queued });
        await queue.EnqueueAsync(new ScanJob(scanId, url));

        try
        {
            // Limit how long the test waits for notifications
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            // Act: start the worker and wait for the scan to complete
            await worker.StartAsync(timeout.Token);
            
            // Verify the first notification
            var running = await notifier.ReadNextAsync(timeout.Token);
            
            Assert.Equal(ScanStatus.Running, running.Status);
            Assert.Equal(scanId, running.ScanId);

            var completed = await notifier.ReadNextAsync(timeout.Token);
            Assert.True(
                completed.Status == ScanStatus.Completed,
                $"Scan ended with {completed.Status}: {completed.ErrorMessage}");
            Assert.Equal(scanId, completed.ScanId);

            // Retrieve saved form observations
            var savedFormObservations = await provider
                .GetRequiredService<IFormObservationStore>()
                .GetFormObservationsAsync(scanId, timeout.Token);

            // Assert that the form observation was SAVED
            var savedForm = Assert.Single(savedFormObservations);

            Assert.Equal(formObservation.FormId, savedForm.FormId);
            Assert.Equal(scanId, savedForm.ScanId);
            Assert.Equal(url, savedForm.SourcePageUrl);

            // Assert that the field observation was also preserved
            var savedField = Assert.Single(savedForm.FieldObservations);

            Assert.Equal(formField.FormFieldId, savedField.FormFieldId);
            Assert.Equal(FormFieldCategory.Email, savedField.Category);

            // Retrieve all findings once
            var allFindings = await provider
                .GetRequiredService<IFindingStore>()
                .GetAsync(scanId, timeout.Token);

            // Filter form findings
            var formFindings = allFindings.Where(f => f.RuleId
                .StartsWith("FORM-", StringComparison.Ordinal))
                .ToArray();

            // Assert that the form detection rule generated a finding
            var formDetectedFinding = Assert.Single(formFindings, f => f.RuleId == "FORM-001");

            Assert.Contains(formObservation.FormId,formDetectedFinding.SupportingObservationIds);

            // Assert that the obvious field category rule generated a finding
            var fieldCategoryFinding = Assert.Single(formFindings, f => f.RuleId == "FORM-004");

            Assert.Contains(formField.FormFieldId,fieldCategoryFinding.SupportingObservationIds);

            // The scenario results should be available after completion
            var reject = await provider.GetRequiredService<IRejectResultStore>()
                .GetAsync(scanId, timeout.Token);
            var accept = await provider.GetRequiredService<IAcceptResultStore>()
                .GetAsync(scanId, timeout.Token);

            Assert.NotNull(reject);
            Assert.NotNull(reject.Comparison);
            Assert.NotNull(accept);
            Assert.NotNull(accept.Comparison);
            Assert.Equal(rejectCookie.Id, Assert.Single(reject.Comparison.RemainingCookies).Id);
            Assert.Equal(rejectRequest.Id, Assert.Single(reject.Comparison.RemainingRequests).Id);
            Assert.Equal(acceptOnlyCookie.Id, Assert.Single(accept.Comparison.AddedCookies).Id);
            Assert.Equal(acceptOnlyRequest.Id, Assert.Single(accept.Comparison.AddedRequests).Id);

            // Filter to CONSENT
            var consentFindings = allFindings
                .Where(f => f.RuleId.StartsWith("CONSENT-", StringComparison.Ordinal))
                .ToArray();

            // Assert the rule IDs and their supporting observation IDs
            Assert.Equal(4, consentFindings.Length);

            var rejectedCookieFinding = Assert.Single(
                consentFindings, f => f.RuleId == "CONSENT-COOKIE-001");
            Assert.Equal(rejectCookie.Id, Assert.Single(rejectedCookieFinding.SupportingObservationIds));

            var rejectedRequestFinding = Assert.Single(
                consentFindings, f => f.RuleId == "CONSENT-REQUEST-001");
            Assert.Equal(rejectRequest.Id, Assert.Single(rejectedRequestFinding.SupportingObservationIds));

            var acceptedCookieFinding = Assert.Single(
                consentFindings, f => f.RuleId == "CONSENT-COOKIE-002");
            Assert.Equal(acceptOnlyCookie.Id, Assert.Single(acceptedCookieFinding.SupportingObservationIds));

            var acceptedRequestFinding = Assert.Single(
                consentFindings, f => f.RuleId == "CONSENT-REQUEST-002");
            Assert.Equal(acceptOnlyRequest.Id, Assert.Single(acceptedRequestFinding.SupportingObservationIds));
        }
        finally
        {
            // Stop the worker even if the test fails
            using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await worker.StopAsync(stopTimeout.Token);
        }
    }
    // HELPER METHOD FOR FORMS AND FIELDS 
    private static void AddFormServices(IServiceCollection services)
    {
        services.AddSingleton<IFormObservationStore,InMemoryFormObservationStore>();
        services.AddScoped<IFormAnalysisRule, FormDetectedRule>();
        services.AddScoped<IFormAnalysisRule, UnclearPrivacyInformationRule>();
        services.AddScoped<IFormAnalysisRule, FormWithoutPrivacyInformationRule>();
        services.AddScoped<IFormAnalysisRule, FormFieldObviousCategoryRule>();
        services.AddScoped<IFormAnalysisRule, FormFieldUnclassifiedCategoryRule>();
        services.AddScoped<FormRulesEngine>();
    }
}
