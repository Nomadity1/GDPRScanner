using System.Linq;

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

using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Network;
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

namespace GDPRScanner.Infrastructure.Tests.Network;

public class NetworkObservationPreservationTests
{
    [Theory]
    [InlineData(NetworkPartyType.FirstParty, true, true)]
    [InlineData(NetworkPartyType.FirstParty, true, false)]
    [InlineData(NetworkPartyType.FirstParty, false, true)]
    [InlineData(NetworkPartyType.FirstParty, false, false)]
    [InlineData(NetworkPartyType.ThirdParty, true, true)]
    [InlineData(NetworkPartyType.ThirdParty, true, false)]
    [InlineData(NetworkPartyType.ThirdParty, false, true)]
    [InlineData(NetworkPartyType.ThirdParty, false, false)]
    [InlineData(NetworkPartyType.Unknown, true, true)]
    [InlineData(NetworkPartyType.Unknown, true, false)]
    [InlineData(NetworkPartyType.Unknown, false, true)]
    [InlineData(NetworkPartyType.Unknown, false, false)]
    public async Task Worker_PreservesNetworkEvidence_InStoresAnalysisAndComparisons(
        NetworkPartyType partyType, bool rejectCompleted, bool acceptCompleted)
    {
        var scanId = Guid.NewGuid();
        const string url = "https://example.com";
        NetworkRequestObservation Request(string name, ConsentState state, NetworkPartyType party, int count) =>
            new($"https://cdn.example.com/{name}?version=2", "cdn.example.com", "fetch", state, party, count);
        // The shared URL changes count and possibly party type, but remains the same request identity.
        var beforeShared = Request("shared", ConsentState.BeforeConsent, NetworkPartyType.Unknown, 2);
        var beforeOnly = Request("before-only", ConsentState.BeforeConsent, NetworkPartyType.Unknown, 4);
        var rejectShared = Request("shared", ConsentState.Rejected, partyType, 5);
        var rejectOnly = Request("reject-only", ConsentState.Rejected, partyType, 3);
        var acceptShared = Request("shared", ConsentState.Accepted, partyType, 9);
        var acceptOnly = Request("accept-only", ConsentState.Accepted, partyType, 7);
        NetworkRequestObservation[] before = [beforeShared, beforeOnly];
        var reject = new RejectScanResult
        {
            Status = rejectCompleted ? RejectScenarioStatus.Completed : RejectScenarioStatus.ObservationFailed,
            NetworkRequests = [rejectShared, rejectOnly]
        };
        var accept = new AcceptScanResult
        {
            Status = acceptCompleted ? AcceptScenarioStatus.Completed : AcceptScenarioStatus.ObservationFailed,
            NetworkRequests = [acceptShared, acceptOnly]
        };
        var result = new WebsiteScanResult
        {
            ScanId = scanId, SourcePageUrl = url,
            NetworkRequestObservations = before, RejectResult = reject, AcceptResult = accept,
            PrivacyPolicyObservation = new PrivacyPolicyObservation(
                PolicyDetectionStatus.NotDetected, searchCompleted: true)
                { ScanId = scanId, SourcePageUrl = url }
        };
        var scanner = new Mock<IWebsiteScanner>();
        scanner.Setup(value => value.ScanAsync(scanId, url, It.IsAny<CancellationToken>())).ReturnsAsync(result);
        var receivedContext = new TaskCompletionSource<ScanAnalysisContext>(TaskCreationOptions.RunContinuationsAsynchronously);
        var rule = new Mock<IAnalysisRule>();
        rule.Setup(value => value.Evaluate(It.IsAny<ScanAnalysisContext>()))
            .Callback<ScanAnalysisContext>(context => receivedContext.TrySetResult(context))
            .Returns(Array.Empty<Finding>());
        var receivedConsent = new TaskCompletionSource<ConsentAnalysisInput>(TaskCreationOptions.RunContinuationsAsynchronously);
        var consentRule = new Mock<IConsentAnalysisRule>();
        consentRule.Setup(value => value.Evaluate(It.IsAny<ConsentAnalysisInput>()))
            .Callback<ConsentAnalysisInput>(input => receivedConsent.TrySetResult(input))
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
        services.AddSingleton<IConsentAnalysisRule>(consentRule.Object);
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

            void Preserved(NetworkRequestObservation expected, NetworkRequestObservation actual)
            {
                Assert.Same(expected, actual);
                Assert.Equal(expected.PartyType, actual.PartyType);
                Assert.Equal(expected.OccurrenceCount, actual.OccurrenceCount);
                Assert.Equal(expected.ConsentState, actual.ConsentState);
            }
            void PreservedSet(IEnumerable<NetworkRequestObservation> expected, IEnumerable<NetworkRequestObservation> actual)
            {
                var expectedArray = expected.ToArray();
                var actualArray = actual.ToArray();
                Assert.Equal(expectedArray.Length, actualArray.Length);
                foreach (var request in expectedArray)
                    Preserved(request, Assert.Single(actualArray, value => value.Id == request.Id));
            }
            // Both rule boundaries must receive the original measurements, with unsuccessful scenarios excluded from context.
            var context = await receivedContext.Task.WaitAsync(timeout.Token);
            var analysis = await receivedConsent.Task.WaitAsync(timeout.Token);
            var expectedContext = before.AsEnumerable();
            if (rejectCompleted) expectedContext = expectedContext.Concat(reject.NetworkRequests);
            if (acceptCompleted) expectedContext = expectedContext.Concat(accept.NetworkRequests);
            PreservedSet(expectedContext, context.NetworkRequestObservations);
            Assert.Same(context, analysis.Context);
            PreservedSet(before, analysis.BeforeRequests);
            Assert.Same(reject, analysis.RejectResult);
            Assert.Same(accept, analysis.AcceptResult);

            // Read from a later scope, as result endpoints do after the worker has saved its evidence.
            using var resultScope = provider.CreateScope();
            var savedBefore = await resultScope.ServiceProvider.GetRequiredService<INetworkObservationStore>().GetAsync(scanId, timeout.Token);
            PreservedSet(before, savedBefore);
            var savedReject = await resultScope.ServiceProvider.GetRequiredService<IRejectResultStore>().GetAsync(scanId, timeout.Token);
            var savedAccept = await resultScope.ServiceProvider.GetRequiredService<IAcceptResultStore>().GetAsync(scanId, timeout.Token);
            Assert.NotNull(savedReject);
            Assert.NotNull(savedAccept);
            PreservedSet(reject.NetworkRequests, savedReject.Scenario.NetworkRequests);
            PreservedSet(accept.NetworkRequests, savedAccept.Scenario.NetworkRequests);

            if (rejectCompleted)
            {
                Assert.NotNull(savedReject.Comparison);
                Preserved(rejectShared, Assert.Single(savedReject.Comparison.RemainingRequests));
                Preserved(rejectOnly, Assert.Single(savedReject.Comparison.AddedRequests));
                Preserved(beforeOnly, Assert.Single(savedReject.Comparison.RemovedRequests));
                Assert.NotNull(analysis.RejectComparison);
                Preserved(rejectShared, Assert.Single(analysis.RejectComparison.RemainingRequests));
            }
            else
            {
                Assert.Null(savedReject.Comparison);
                Assert.Null(analysis.RejectComparison);
            }
            if (acceptCompleted)
            {
                Assert.NotNull(savedAccept.Comparison);
                Preserved(acceptShared, Assert.Single(savedAccept.Comparison.RemainingRequests));
                Preserved(acceptOnly, Assert.Single(savedAccept.Comparison.AddedRequests));
                Preserved(beforeOnly, Assert.Single(savedAccept.Comparison.RemovedRequests));
                Assert.NotNull(analysis.AcceptComparison);
                Preserved(acceptShared, Assert.Single(analysis.AcceptComparison.RemainingRequests));
            }
            else
            {
                Assert.Null(savedAccept.Comparison);
                Assert.Null(analysis.AcceptComparison);
            }
        }
        finally
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await worker.StopAsync(stop.Token);
        }
    }
}
