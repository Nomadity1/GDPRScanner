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

using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Domain.Enums.PrivacyPolicies;

using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Scanning;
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
using Microsoft.Extensions.Logging;

using Moq;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

public class ScanHttpFailureTests
{
    [Theory]
    [InlineData(403, "denied the scanner access")]
    [InlineData(401, "requires authentication")]
    [InlineData(404, "page was not found")]
    [InlineData(429, "limiting requests")]
    [InlineData(503, "could not be completed")]
    public async Task FailedMainPage_ReportsSafeMessage_AndLogsHttpStatus(int statusCode, string expectedMessage)
    {
        await using var server = new PolicyTestServer();
        server.HttpStatusCodes["/denied"] = statusCode;
        server.HtmlPages["/denied"] = "<html><body>private-response-detail</body></html>";
        var logs = new CaptureLogs();
        var scanId = Guid.NewGuid();
        var url = server.Origin + "/denied";
        var queue = new InMemoryScanQueue();
        var states = new InMemoryScanStateStore();
        var notifier = new RecordingScanStatusNotifier();
        var services = new ServiceCollection();
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
        services.AddLogging(builder => builder.AddProvider(logs));
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddScoped<RejectComparisonService>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
        services.AddScoped<AcceptComparisonService>();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(states);
        services.AddSingleton<IWebsiteScanner>(new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync));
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
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            await worker.StartAsync(timeout.Token);
            Assert.Equal(ScanStatus.Running, (await notifier.ReadNextAsync(timeout.Token)).Status);
            var terminal = await notifier.ReadNextAsync(timeout.Token);
            Assert.Equal(ScanStatus.Failed, terminal.Status);
            Assert.Contains($"HTTP {statusCode}", terminal.ErrorMessage);
            Assert.Contains(expectedMessage, terminal.ErrorMessage);
            Assert.DoesNotContain("private-response-detail", terminal.ErrorMessage);
            Assert.Equal(terminal.ErrorMessage, states.Get(scanId)!.ErrorMessage);
            Assert.Contains(logs.Entries, entry => entry.Any(pair => pair.Key == "StatusCode" && Equals(pair.Value, statusCode)));
            // Failed navigation must not fabricate successful policy or network evidence.
            Assert.Null(provider.GetRequiredService<IPrivacyPolicyStore>().Get(scanId));
            Assert.Empty(await provider.GetRequiredService<INetworkObservationStore>().GetAsync(scanId));
        }
        finally
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await worker.StopAsync(stop.Token);
        }
    }

    private sealed class CaptureLogs : ILoggerProvider
    {
        public ConcurrentQueue<KeyValuePair<string, object?>[]> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(this);
        public void Dispose() { }

        private sealed class CaptureLogger(CaptureLogs owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (state is IEnumerable<KeyValuePair<string, object?>> values)
                    owner.Entries.Enqueue(values.ToArray());
            }
        }
    }
}
