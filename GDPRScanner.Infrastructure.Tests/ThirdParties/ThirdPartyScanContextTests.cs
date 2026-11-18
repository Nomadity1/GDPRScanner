using System.Collections.Concurrent;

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
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;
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

namespace GDPRScanner.Infrastructure.Tests.ThirdParties;

public class ThirdPartyScanContextTests
{
    private static CookieObservation Cookie(string domain, ConsentState state,
        CookiePartyType party = CookiePartyType.ThirdParty) =>
        new("session", domain, "/", true, true, "Lax", null, state, party);

    private static NetworkRequestObservation Request(string domain, ConsentState state,
        NetworkPartyType party = NetworkPartyType.ThirdParty) =>
        new("https://" + domain + "/resource", domain, "fetch", state, party, 5);

    [Theory]
    [InlineData(RejectScenarioStatus.Completed, AcceptScenarioStatus.Completed)]
    [InlineData(RejectScenarioStatus.Completed, AcceptScenarioStatus.ObservationFailed)]
    [InlineData(RejectScenarioStatus.ObservationFailed, AcceptScenarioStatus.Completed)]
    [InlineData(RejectScenarioStatus.SettingsUnsupported, AcceptScenarioStatus.ControlMissing)]
    [InlineData(null, null)]
    [InlineData(null, AcceptScenarioStatus.Completed)]
    [InlineData(RejectScenarioStatus.Completed, null)]
    public async Task Worker_ProvidesSummariesToRules_AndKeepsScansSeparate(
        RejectScenarioStatus? rejectStatus, AcceptScenarioStatus? acceptStatus)
    {
        var scanId = Guid.NewGuid();
        const string url = "https://example.com/";
        var result = new WebsiteScanResult
        {
            ScanId = scanId, SourcePageUrl = url,
            PrivacyPolicyObservation = Policy(scanId),
            CookieObservations = [
                Cookie(".WWW.GOOGLE-ANALYTICS.COM", ConsentState.BeforeConsent),
                Cookie("unknown-provider.example", ConsentState.BeforeConsent),
                Cookie("youtube.com", ConsentState.BeforeConsent, CookiePartyType.Unknown)],
            NetworkRequestObservations = [
                Request("www.google-analytics.com", ConsentState.BeforeConsent),
                Request("www.youtube.com", ConsentState.BeforeConsent, NetworkPartyType.FirstParty)],
            // Include data even for unsuccessful scenarios to catch accidental promotion
            // of partial measurements into after-consent evidence.
            RejectResult = rejectStatus is null ? null : new RejectScanResult
            {
                Status = rejectStatus.Value,
                Cookies = [Cookie("www.google-analytics.com", ConsentState.Rejected)],
                NetworkRequests = [Request("player.vimeo.com", ConsentState.Rejected)]
            },
            AcceptResult = acceptStatus is null ? null : new AcceptScanResult
            {
                Status = acceptStatus.Value,
                Cookies = [Cookie(".www.youtube-nocookie.com", ConsentState.Accepted)],
                NetworkRequests = [Request("unknown-source.example", ConsentState.Accepted)]
            }
        };
        var scanner = new Mock<IWebsiteScanner>();
        scanner.Setup(value => value.ScanAsync(It.IsAny<Guid>(), url, It.IsAny<CancellationToken>()))
            .Returns((Guid id, string _, CancellationToken _) => Task.FromResult(id == scanId ? result :
                new WebsiteScanResult { ScanId = id, SourcePageUrl = url, PrivacyPolicyObservation = Policy(id) }));
        var contexts = new ConcurrentDictionary<Guid, ScanAnalysisContext>();
        var consentContexts = new ConcurrentDictionary<Guid, ScanAnalysisContext>();
        var rule = new Mock<IAnalysisRule>();
        rule.Setup(value => value.Evaluate(It.IsAny<ScanAnalysisContext>()))
            .Callback<ScanAnalysisContext>(context => contexts[context.ScanId] = context)
            .Returns(Array.Empty<Finding>());
        var consentRule = new Mock<IConsentAnalysisRule>();
        consentRule.Setup(value => value.Evaluate(It.IsAny<ConsentAnalysisInput>()))
            .Callback<ConsentAnalysisInput>(input => consentContexts[input.Context.ScanId] = input.Context)
            .Returns(Array.Empty<Finding>());

        var queue = new InMemoryScanQueue();
        var states = new InMemoryScanStateStore();
        var notifier = new RecordingScanStatusNotifier();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(states);
        services.AddSingleton<IWebsiteScanner>(scanner.Object);
        services.AddSingleton<IScanStatusNotifier>(notifier);
        services.AddSingleton<IAnalysisRule>(rule.Object);
        services.AddSingleton<IConsentAnalysisRule>(consentRule.Object);
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        services.AddSingleton<INetworkObservationStore, InMemoryNetworkObservationStore>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddSingleton<IPrivacyPolicyStore, InMemoryPrivacyPolicyStore>();
        services.AddScoped<RejectComparisonService>();
        services.AddScoped<AcceptComparisonService>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IPrivacyPolicyLocator, TestPrivacyPolicyLocator>();
        services.AddSingleton<IPrivacyPolicyFetcher, TestPrivacyPolicyFetcher>();
        services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
        services.AddScoped<PrivacyPolicyService>();
        services.AddScoped<PrivacyPolicyRulesEngine>();
        services.AddFormServices();
        services.AddSingleton<ScanWorker>();

        await using var provider = services.BuildServiceProvider();
        var worker = provider.GetRequiredService<ScanWorker>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            await worker.StartAsync(timeout.Token);
            await RunScan(scanId);
            var context = contexts[scanId];
            Assert.Same(context, consentContexts[scanId]);
            var expected = new HashSet<(string, ConsentState)>
            {
                ("www.google-analytics.com", ConsentState.BeforeConsent),
                ("unknown-provider.example", ConsentState.BeforeConsent)
            };
            if (rejectStatus == RejectScenarioStatus.Completed)
            {
                expected.Add(("www.google-analytics.com", ConsentState.Rejected));
                expected.Add(("player.vimeo.com", ConsentState.Rejected));
            }
            if (acceptStatus == AcceptScenarioStatus.Completed)
            {
                expected.Add(("www.youtube-nocookie.com", ConsentState.Accepted));
                expected.Add(("unknown-source.example", ConsentState.Accepted));
            }
            Assert.Equal(expected.Count, context.ThirdPartyDomainObservations.Count);
            Assert.True(expected.SetEquals(context.ThirdPartyDomainObservations.Select(item => (item.Domain, item.ConsentState))));
            var known = Assert.Single(context.ThirdPartyDomainObservations,
                item => item.Domain == "www.google-analytics.com" && item.ConsentState == ConsentState.BeforeConsent);
            Assert.Equal("Google Analytics", known.ServiceName);
            Assert.Equal("Analytics", known.ServiceCategory);
            Assert.Equal(2, known.ObservationCount);
            Assert.Equal(5, known.RequestCount);
            Assert.NotNull(known.KnownService);
            Assert.Contains("google-analytics.com", known.KnownService.Domains);
            Assert.All(context.ThirdPartyDomainObservations.Where(item => item.Domain.EndsWith(".example")), item =>
            {
                Assert.Null(item.KnownService);
                Assert.Null(item.ServiceName);
                Assert.Null(item.ServiceCategory);
            });
            if (rejectStatus == RejectScenarioStatus.Completed)
            {
                var rejectedCookie = Assert.Single(context.ThirdPartyDomainObservations,
                    item => item.Domain == "www.google-analytics.com" && item.ConsentState == ConsentState.Rejected);
                Assert.Equal((1, 0), (rejectedCookie.ObservationCount, rejectedCookie.RequestCount));
            }
            if (acceptStatus == AcceptScenarioStatus.Completed)
            {
                var acceptedRequest = Assert.Single(context.ThirdPartyDomainObservations,
                    item => item.Domain == "unknown-source.example" && item.ConsentState == ConsentState.Accepted);
                Assert.Equal((1, 5), (acceptedRequest.ObservationCount, acceptedRequest.RequestCount));
            }
            // A later scan on the same worker must not inherit the previous scan's summary.
            var emptyScanId = Guid.NewGuid();
            await RunScan(emptyScanId);
            Assert.Empty(contexts[emptyScanId].ThirdPartyDomainObservations);
            Assert.NotSame(context, contexts[emptyScanId]);
            Assert.Equal(expected.Count, context.ThirdPartyDomainObservations.Count);
            var firstSaved = await provider.GetRequiredService<IThirdPartyDomainStore>().GetAsync(scanId, timeout.Token);
            Assert.NotNull(firstSaved);
            Assert.Equal(expected.Count, firstSaved.Count);
        }
        finally
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await worker.StopAsync(stop.Token);
        }

        async Task RunScan(Guid id)
        {
            states.Add(new ScanState { Id = id, Url = url, Status = ScanStatus.Queued });
            await queue.EnqueueAsync(new ScanJob(id, url));
            var running = await notifier.ReadNextAsync(timeout.Token);
            Assert.Equal(ScanStatus.Running, running.Status);
            Assert.Equal(id, running.ScanId);
            var completed = await notifier.ReadNextAsync(timeout.Token);
            Assert.True(completed.Status == ScanStatus.Completed, completed.ErrorMessage);
            Assert.Equal(id, completed.ScanId);
            // Simulate a result request in a later DI scope, immediately after Completed.
            // Both nonempty and empty summaries must already be saved at that point.
            using var resultScope = provider.CreateScope();
            var saved = await resultScope.ServiceProvider.GetRequiredService<IThirdPartyDomainStore>()
                .GetAsync(id, timeout.Token);
            Assert.NotNull(saved);
            Assert.Equal(contexts[id].ThirdPartyDomainObservations.Count, saved.Count);
            foreach (var observation in contexts[id].ThirdPartyDomainObservations)
                Assert.Same(observation, Assert.Single(saved, item => item.Id == observation.Id));
        }

        static PrivacyPolicyObservation Policy(Guid id) => new(PolicyDetectionStatus.NotDetected, true)
        { ScanId = id, SourcePageUrl = url };
    }
}
