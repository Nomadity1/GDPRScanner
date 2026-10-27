using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Analysis;
using GDPRScanner.Application.Interfaces.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Rules.Consent;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Domain.Entities.Cookies;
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
using GDPRScanner.Infrastructure.Tests.TestDoubles;
using GDPRScanner.Infrastructure.Workers;
using GDPRScanner.Shared.Enums;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace GDPRScanner.Infrastructure.Tests.Consent;

public class AcceptBaselineFallbackWorkerTests
{
    [Theory]
    [InlineData(RejectScenarioStatus.SettingsUnsupported, true)]
    [InlineData(RejectScenarioStatus.Completed, false)]
    public async Task Worker_SavesFallbackOnlyWhenRejectComparisonIsUnavailable(
        RejectScenarioStatus rejectStatus, bool expectedFallback)
    {
        var scanId = Guid.NewGuid();
        const string url = "https://example.com";
        var cookie = new CookieObservation("new", "example.com", "/", true, false,
            "Lax", null, ConsentState.Accepted);
        var scanner = new Mock<IWebsiteScanner>();
        scanner.Setup(value => value.ScanAsync(scanId, url, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WebsiteScanResult
            {
                ScanId = scanId,
                SourcePageUrl = url,
                RejectResult = new RejectScanResult { Status = rejectStatus },
                AcceptResult = new AcceptScanResult
                {
                    Status = AcceptScenarioStatus.Completed,
                    Cookies = [cookie]
                },
                PrivacyPolicyObservation = new PrivacyPolicyObservation(
                    PolicyDetectionStatus.NotDetected, searchCompleted: true)
                {
                    ScanId = scanId,
                    SourcePageUrl = url
                }
            });

        var queue = new InMemoryScanQueue();
        var states = new InMemoryScanStateStore();
        var notifier = new RecordingScanStatusNotifier();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(states);
        services.AddSingleton<IWebsiteScanner>(scanner.Object);
        services.AddSingleton<IScanStatusNotifier>(notifier);
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddSingleton<IConsentComparisonResultStore, InMemoryConsentComparisonResultStore>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddScoped<RejectComparisonService>();
        services.AddScoped<AcceptComparisonService>();
        services.AddScoped<ConsentAnalyzer>();
        services.AddScoped<IConsentAnalysisRule, CookiesAddedAfterAcceptBaselineRule>();
        services.AddScoped<IConsentAnalysisRule, RequestsAddedAfterAcceptBaselineRule>();
        services.AddSingleton<IPrivacyPolicyLocator, TestPrivacyPolicyLocator>();
        services.AddSingleton<IPrivacyPolicyFetcher, TestPrivacyPolicyFetcher>();
        services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
        services.AddScoped<PrivacyPolicyService>();
        services.AddScoped<PrivacyPolicyRulesEngine>();
        services.AddSingleton<IPrivacyPolicyStore, InMemoryPrivacyPolicyStore>();
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        services.AddSingleton<INetworkObservationStore, InMemoryNetworkObservationStore>();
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
            var completed = await notifier.ReadNextAsync(timeout.Token);
            Assert.Equal(ScanStatus.Completed, completed.Status);
            var findings = await provider.GetRequiredService<IFindingStore>().GetAsync(scanId, timeout.Token);
            var fallback = findings.Where(finding => finding.RuleId == "CONSENT-COOKIE-003").ToArray();
            if (expectedFallback)
                Assert.Equal(cookie.Id, Assert.Single(Assert.Single(fallback).SupportingObservationIds));
            else
                Assert.Empty(fallback);
        }
        finally
        {
            using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await worker.StopAsync(stopTimeout.Token);
        }
    }
}
