using GDPRScanner.Infrastructure.Storage.Findings;
using GDPRScanner.Infrastructure.Storage.Consent;
using GDPRScanner.Infrastructure.Storage.Cookies;
using GDPRScanner.Infrastructure.Storage.Network;
using GDPRScanner.Infrastructure.Storage.PrivacyPolicy;
using GDPRScanner.Infrastructure.Storage.Scanning;
using GDPRScanner.Infrastructure.Storage.ThirdParties;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Services.ThirdParties;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Abstractions.ThirdParties;
using GDPRScanner.Application.Analysis;
using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Tests.TestDoubles;
using GDPRScanner.Infrastructure.Tests.TestSupport;
using GDPRScanner.Infrastructure.Workers;
using GDPRScanner.Shared.Enums;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using GDPRScanner.Domain.Entities.Findings;

using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Application.Models.Consent;

namespace GDPRScanner.Infrastructure.Tests.Cookies;

public class CookiePartyPreservationTests
{
    [Theory]
    [InlineData(CookiePartyType.FirstParty, true)]
    [InlineData(CookiePartyType.ThirdParty, true)]
    [InlineData(CookiePartyType.Unknown, true)]
    [InlineData(CookiePartyType.FirstParty, false)]
    [InlineData(CookiePartyType.ThirdParty, false)]
    [InlineData(CookiePartyType.Unknown, false)]
    public async Task Worker_PreservesPartyType_InResultsStoresAndAnalysis(
        CookiePartyType partyType, bool completedScenarios)
    {
        var scanId = Guid.NewGuid();
        const string url = "https://example.com";
        CookieObservation Cookie(ConsentState state) =>
            new("shared", ".example.com", "/", true, true, "Lax", null, state, partyType);
        var before = Cookie(ConsentState.BeforeConsent);
        var rejected = Cookie(ConsentState.Rejected);
        var accepted = Cookie(ConsentState.Accepted);
        var reject = new RejectScanResult
        {
            Status = completedScenarios ? RejectScenarioStatus.Completed : RejectScenarioStatus.ObservationFailed,
            ErrorMessage = completedScenarios ? null : "Reject measurement failed.",
            Cookies = [rejected]
        };
        var accept = new AcceptScanResult
        {
            Status = completedScenarios ? AcceptScenarioStatus.Completed : AcceptScenarioStatus.ObservationFailed,
            Cookies = [accepted]
        };
        var result = new WebsiteScanResult
        {
            ScanId = scanId,
            SourcePageUrl = url,
            CookieObservations = [before],
            RejectResult = reject,
            AcceptResult = accept,
            PrivacyPolicyObservation = new PrivacyPolicyObservation(
                PolicyDetectionStatus.NotDetected, searchCompleted: true)
                { ScanId = scanId, SourcePageUrl = url }
        };
        var scanner = new Mock<IWebsiteScanner>();
        scanner.Setup(value => value.ScanAsync(scanId, url, It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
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
            Assert.Equal(ScanStatus.Running, (await notifier.ReadNextAsync(timeout.Token)).Status);
            Assert.Equal(ScanStatus.Completed, (await notifier.ReadNextAsync(timeout.Token)).Status);

            void Preserved(CookieObservation expected, CookieObservation actual)
            {
                // Keeping the same immutable observation also preserves its ID and cookie attributes.
                Assert.Same(expected, actual);
                Assert.Equal(partyType, actual.PartyType);
                Assert.Equal(expected.ConsentState, actual.ConsentState);
            }

            var context = await receivedContext.Task.WaitAsync(timeout.Token);
            Assert.Equal(reject.Status, context.RejectStatus);
            Assert.Equal(reject.ErrorMessage, context.RejectErrorMessage);
            Assert.Equal(completedScenarios ? 3 : 1, context.CookieObservations.Count);
            Preserved(before, context.CookieObservations.Single(cookie => cookie.ConsentState == ConsentState.BeforeConsent));
            if (completedScenarios)
            {
                Preserved(rejected, context.CookieObservations.Single(cookie => cookie.ConsentState == ConsentState.Rejected));
                Preserved(accepted, context.CookieObservations.Single(cookie => cookie.ConsentState == ConsentState.Accepted));
            }

            // Baseline and scenario stores stay separate, as required by the existing result endpoints.
            var baseline = await provider.GetRequiredService<ICookieObservationStore>().GetAsync(scanId, timeout.Token);
            Preserved(before, Assert.Single(baseline));
            var savedReject = await provider.GetRequiredService<IRejectResultStore>().GetAsync(scanId, timeout.Token);
            var savedAccept = await provider.GetRequiredService<IAcceptResultStore>().GetAsync(scanId, timeout.Token);
            Assert.NotNull(savedReject);
            Assert.NotNull(savedAccept);
            Preserved(rejected, Assert.Single(savedReject.Scenario.Cookies));
            Preserved(accepted, Assert.Single(savedAccept.Scenario.Cookies));
            if (completedScenarios)
            {
                // Adding party classification must not change cookie identity in consent comparisons.
                Assert.Equal(partyType, Assert.Single(savedReject.Comparison!.RemainingCookies).PartyType);
                Assert.Equal(partyType, Assert.Single(savedAccept.Comparison!.RemainingCookies).PartyType);
                Assert.Empty(savedReject.Comparison.AddedCookies);
                Assert.Empty(savedAccept.Comparison.AddedCookies);
            }
            else
            {
                Assert.Null(savedReject.Comparison);
                Assert.Null(savedAccept.Comparison);
            }
        }
        finally
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await worker.StopAsync(stop.Token);
        }
    }
}
