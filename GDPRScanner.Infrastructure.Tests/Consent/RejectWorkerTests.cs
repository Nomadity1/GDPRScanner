using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Abstractions.ThirdParties;
using GDPRScanner.Application.Analysis;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Services.ThirdParties;

using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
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

/// <summary>
/// Verifies that the worker compares only the original BeforeConsent observations,
/// preserves failed scenarios without comparisons and saves results before announcing completion.
/// </summary>
public class RejectWorkerTests
{
    private readonly ServiceProvider _serviceProvider;

    public RejectWorkerTests()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddScoped<AcceptComparisonService>();
        _serviceProvider = services.BuildServiceProvider();
    }

    [Theory]
    [InlineData(RejectScenarioStatus.Completed)]
    [InlineData(RejectScenarioStatus.ControlMissing)]
    [InlineData(RejectScenarioStatus.InteractionFailed)]
    [InlineData(RejectScenarioStatus.ObservationFailed)]
    [InlineData(RejectScenarioStatus.NotAttempted)]
    [InlineData(null)]
    public async Task Worker_StoresRejectResultBeforeCompleted(RejectScenarioStatus? rejectStatus)
    {
        var id = Guid.NewGuid();
        const string url = "https://example.com";
        var beforeCookies = new[] { Cookie("shared", ConsentState.BeforeConsent), Cookie("beforeOnly", ConsentState.BeforeConsent) };
        var beforeRequests = new[] { Request("shared", ConsentState.BeforeConsent), Request("beforeOnly", ConsentState.BeforeConsent) };
        var reject = rejectStatus is null ? null : new RejectScanResult
        {
            Status = rejectStatus.Value,
            ErrorMessage = rejectStatus == RejectScenarioStatus.Completed ? null : "Reject was not completed.",
            Cookies = rejectStatus == RejectScenarioStatus.Completed
                ? new[] { Cookie("shared", ConsentState.Rejected), Cookie("afterOnly", ConsentState.Rejected) }
                : Array.Empty<CookieObservation>(),
            NetworkRequests = rejectStatus == RejectScenarioStatus.Completed
                ? new[] { Request("shared", ConsentState.Rejected), Request("afterOnly", ConsentState.Rejected) }
                : Array.Empty<NetworkRequestObservation>()
        };
        var scanner = new Mock<IWebsiteScanner>();
        scanner.Setup(value => value.ScanAsync(id, url, It.IsAny<CancellationToken>())).ReturnsAsync(new WebsiteScanResult
        {
            ScanId = id, SourcePageUrl = url,
            CookieObservations = beforeCookies,
            NetworkRequestObservations = beforeRequests,
            RejectResult = reject,
            PrivacyPolicyObservation = new PrivacyPolicyObservation(PolicyDetectionStatus.NotDetected, true)
            { ScanId = id, SourcePageUrl = url }
        });

        var store = new InMemoryRejectResultStore();
        var queue = new InMemoryScanQueue();
        var states = new InMemoryScanStateStore();
        var announced = new TaskCompletionSource<(ScanStatus Status, RejectAnalysisResult? Result)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var notifier = new Mock<IScanStatusNotifier>();
        // Read storage inside the notification itself, not later after a possible race.
        notifier.Setup(value => value.NotifyStatusChangedAsync(
                id, It.IsAny<ScanStatus>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid scanId, ScanStatus status, string? _, CancellationToken token) =>
            {
                if (status is ScanStatus.Completed or ScanStatus.Failed)
                    announced.TrySetResult((status, await store.GetAsync(scanId, token)));
            });

        var services = new ServiceCollection();
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
        services.AddLogging();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(states);
        services.AddSingleton<IWebsiteScanner>(scanner.Object);
        services.AddSingleton<IRejectResultStore>(store);
        services.AddScoped<RejectComparisonService>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddScoped<AcceptComparisonService>();
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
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
        services.AddSingleton<IScanStatusNotifier>(notifier.Object);
        services.AddSingleton<ScanWorker>();

        await using var provider = services.BuildServiceProvider();
        var worker = provider.GetRequiredService<ScanWorker>();
        states.Add(new ScanState { Id = id, Url = url, Status = ScanStatus.Queued });
        await queue.EnqueueAsync(new ScanJob(id, url));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            await worker.StartAsync(timeout.Token);
            var completion = await announced.Task.WaitAsync(timeout.Token);
            Assert.Equal(ScanStatus.Completed, completion.Status);
            if (reject is null)
            {
                Assert.Null(completion.Result);
                return;
            }

            var saved = completion.Result;
            Assert.NotNull(saved);
            Assert.Equal(id, saved.ScanId);
            Assert.Equal(reject.Status, saved.Scenario.Status);
            Assert.Equal(reject.ErrorMessage, saved.Scenario.ErrorMessage);
            Assert.Equal(reject.Cookies.Select(cookie => cookie.Id), saved.Scenario.Cookies.Select(cookie => cookie.Id));
            Assert.Equal(reject.NetworkRequests.Select(request => request.Id), saved.Scenario.NetworkRequests.Select(request => request.Id));
            if (rejectStatus == RejectScenarioStatus.Completed)
            {
                Assert.NotNull(saved.Comparison);
                Assert.Equal("afterOnly", Assert.Single(saved.Comparison.AddedCookies).Name);
                Assert.Equal("beforeOnly", Assert.Single(saved.Comparison.RemovedCookies).Name);
                Assert.Equal("shared", Assert.Single(saved.Comparison.RemainingCookies).Name);
                Assert.EndsWith("/afterOnly", Assert.Single(saved.Comparison.AddedRequests).RequestUrl);
                Assert.EndsWith("/beforeOnly", Assert.Single(saved.Comparison.RemovedRequests).RequestUrl);
                Assert.EndsWith("/shared", Assert.Single(saved.Comparison.RemainingRequests).RequestUrl);
            }
            else
            {
                Assert.Null(saved.Comparison);
            }

            // Existing endpoints continue to receive the original BeforeConsent measurements.
            var cookies = await provider.GetRequiredService<ICookieObservationStore>().GetAsync(id);
            var requests = await provider.GetRequiredService<INetworkObservationStore>().GetAsync(id);
            Assert.All(cookies, cookie => Assert.Equal(ConsentState.BeforeConsent, cookie.ConsentState));
            Assert.All(requests, request => Assert.Equal(ConsentState.BeforeConsent, request.ConsentState));
        }
        finally
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await worker.StopAsync(stop.Token);
        }
    }

    private static CookieObservation Cookie(string name, ConsentState state) =>
        new(name, "example.com", "/", true, false, "Lax", null, state);
    private static NetworkRequestObservation Request(string name, ConsentState state) =>
        new("https://example.com/" + name, "example.com", "fetch", state);
}
