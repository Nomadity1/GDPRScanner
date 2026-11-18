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

using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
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

using Moq;

namespace GDPRScanner.Infrastructure.Tests.Consent;

public class ConsentWorkerTests
{
    [Theory]
    [InlineData(ConsentDetectionStatus.Detected)]
    [InlineData(ConsentDetectionStatus.NotDetected)]
    [InlineData(ConsentDetectionStatus.Failed)]
    [InlineData(null)]
    public async Task Worker_PassesConsentObservationToAnalysis_AndCompletes(
        ConsentDetectionStatus? detectionStatus)
    {
        var scanId = Guid.NewGuid();
        const string url = "https://example.com";
        var observation = detectionStatus is null ? null : new ConsentObservation
        {
            ScanId = scanId,
            SourcePageUrl = url,
            DetectionStatus = detectionStatus.Value,
            AcceptControlDetected = detectionStatus == ConsentDetectionStatus.Detected,
            RejectControlDetected = detectionStatus == ConsentDetectionStatus.Detected,
            ErrorMessage = detectionStatus == ConsentDetectionStatus.Failed
                ? "Consent detection could not be completed."
                : null
        };

        // Return controlled scan data; this test exercises the worker, not a browser.
        var scanner = new Mock<IWebsiteScanner>();
        scanner.Setup(value => value.ScanAsync(scanId, url, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WebsiteScanResult
            {
                ScanId = scanId,
                SourcePageUrl = url,
                ConsentObservation = observation,
                PrivacyPolicyObservation = new PrivacyPolicyObservation(
                    PolicyDetectionStatus.NotDetected, searchCompleted: true)
                {
                    ScanId = scanId,
                    SourcePageUrl = url
                }
            });

        // Capture the context at the existing analysis boundary.
        // This no-op test rule adds no consent rules to production.
        var receivedContext = new TaskCompletionSource<ScanAnalysisContext>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var rule = new Mock<IAnalysisRule>();
        rule.Setup(value => value.Evaluate(It.IsAny<ScanAnalysisContext>()))
            .Callback<ScanAnalysisContext>(context => receivedContext.TrySetResult(context))
            .Returns(Array.Empty<Finding>());

        var queue = new InMemoryScanQueue();
        var states = new InMemoryScanStateStore();
        var notifier = new RecordingScanStatusNotifier();
        var services = new ServiceCollection();
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
        services.AddLogging();
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddScoped<RejectComparisonService>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddScoped<AcceptComparisonService>();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(states);
        services.AddSingleton<IWebsiteScanner>(scanner.Object);
        services.AddSingleton<IAnalysisRule>(rule.Object);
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
        services.AddSingleton<IScanStatusNotifier>(notifier);
        services.AddSingleton<ScanWorker>();


        await using var provider = services.BuildServiceProvider();
        var worker = provider.GetRequiredService<ScanWorker>();
        states.Add(new ScanState { Id = scanId, Url = url, Status = ScanStatus.Queued });
        await queue.EnqueueAsync(new ScanJob(scanId, url));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        try
        {
            await worker.StartAsync(timeout.Token);
            var running = await notifier.ReadNextAsync(timeout.Token);
            Assert.Equal(ScanStatus.Running, running.Status);

            var completed = await notifier.ReadNextAsync(timeout.Token);
            Assert.Equal(scanId, completed.ScanId);
            Assert.Equal(ScanStatus.Completed, completed.Status);
            Assert.Null(completed.ErrorMessage);

            Assert.True(receivedContext.Task.IsCompletedSuccessfully);
            var context = await receivedContext.Task;
            // Preserve the observation itself, including IDs, timestamps and error details.
            Assert.Equal(scanId, context.ScanId);
            Assert.Same(observation, context.ConsentObservation);
            // A result is retrievable when the worker announces completion.
            var consentStore = provider.GetRequiredService<IConsentObservationStore>();
            Assert.Same(observation, await consentStore.GetAsync(scanId, timeout.Token));

            // Failed detection is an observation, not a failure of the overall scan.
            // A missing observation is also preserved as null rather than invented data.
            Assert.Equal(ScanStatus.Completed, states.Get(scanId)!.Status);
        }
        finally
        {
            using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await worker.StopAsync(stopTimeout.Token);
        }
    }
}
