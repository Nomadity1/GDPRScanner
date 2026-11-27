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

using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.PrivacyPolicies;

using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Storage.Consent;
using GDPRScanner.Infrastructure.Storage.Cookies;
using GDPRScanner.Infrastructure.Storage.Findings;
using GDPRScanner.Infrastructure.Storage.Network;
using GDPRScanner.Infrastructure.Storage.PrivacyPolicy;
using GDPRScanner.Infrastructure.Storage.Scanning;
using GDPRScanner.Infrastructure.Storage.ThirdParties;
using GDPRScanner.Infrastructure.Tests.Consent;
using GDPRScanner.Infrastructure.Tests.TestSupport;
using GDPRScanner.Infrastructure.Workers;

using GDPRScanner.Shared.Enums;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Tests.PrivacyPolicy;

// These tests launch real Chromium against controlled local HTTP pages.
// Install the Playwright Chromium binary before running this test class.
[Trait("Category", "BrowserIntegration")]
public class PolicyBrowserIntegrationTests
{
    [Fact]
    public async Task Scanner_FindsPersonalDataLinkRenderedAfterInitialPageLoad()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/late-policy"] = """
            <html><body><a href="/kontakt">Kontakt</a>
            <script>
                setTimeout(() => {
                    const footer = document.createElement("footer");
                    footer.innerHTML = '<a href="/om-oss/behandling-av-personuppgifter/">Behandling av personuppgifter</a>';
                    document.body.append(footer);
                }, 4000);
            </script></body></html>
            """;
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/late-policy", timeout.Token);

        Assert.Equal(PolicyDetectionStatus.Found, result.PrivacyPolicyObservation?.DetectionStatus);
        Assert.Equal(server.Origin + "/om-oss/behandling-av-personuppgifter", result.PrivacyPolicyObservation?.PolicyUrl);
        Assert.Equal("Behandling av personuppgifter", result.PrivacyPolicyObservation?.MatchedLinkText);
    }

    [Fact]
    public async Task Scanner_KeepsFooterPolicyLink_WhenScriptsInsertOtherLinks()
    {
        await using var server = new PolicyTestServer();
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync);
        var scanId = Guid.NewGuid();
        var result = await scanner.ScanAsync(scanId, server.Origin + "/changing-links");
        var observation = Assert.IsType<PrivacyPolicyObservation>(result.PrivacyPolicyObservation);
        Assert.Equal(scanId, result.ScanId);
        Assert.Equal(scanId, observation.ScanId);

        Assert.Equal(PolicyDetectionStatus.Found, observation.DetectionStatus);
        Assert.Equal(server.Origin + "/redirect-policy", observation.PolicyUrl);
        Assert.Equal("Personuppgiftspolicy - Privacy Policy", observation.MatchedLinkText);

        var cookieInformation = Assert.IsType<CookieInformationObservation>(
            result.CookieInformationObservation);
        Assert.Equal(CookieInformationDetectionStatus.Found, cookieInformation.DetectionStatus);
        Assert.Equal(server.Origin + "/cookie-policy", cookieInformation.InformationUrl);
        Assert.Equal("Cookie Policy", cookieInformation.MatchedLinkText);
    }

    [Fact]
    public async Task Fetch_ExtractsVisibleText_Title_AndFinalRedirectUrl()
    {
        await using var server = new PolicyTestServer();
        var fetcher = new PrivacyPolicyFetcher(Playwright.CreateAsync, server.IsAllowedAsync);
        var observationId = Guid.NewGuid();
        var before = DateTimeOffset.UtcNow;

        var policy = await fetcher.FetchAsync(observationId, server.Origin + "/redirect-policy");

        Assert.Equal(observationId, policy.ObservationId);
        Assert.Equal(server.Origin + "/policy", policy.FinalUrl);
        Assert.Equal("Controlled privacy policy", policy.PageTitle);
        Assert.Contains("We keep account data for thirty days.", policy.Text);
        Assert.DoesNotContain("HIDDEN_SECRET", policy.Text);
        Assert.DoesNotContain("HIDDEN_ATTRIBUTE", policy.Text);
        Assert.DoesNotContain("SCRIPT_SECRET", policy.Text);
        Assert.InRange(policy.RetrievedAtUtc, before, DateTimeOffset.UtcNow);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Navigation_TimesOut_WhenServerDoesNotRespond(bool fetchPolicy)
    {
        await using var server = new PolicyTestServer();
        // Shorten only navigation timeouts; browser launch retains its normal budget.
        var task = fetchPolicy
            ? (Task)new PrivacyPolicyFetcher(Playwright.CreateAsync, server.IsAllowedAsync, 500)
                .FetchAsync(Guid.NewGuid(), server.Origin + "/slow")
            : new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync, 500).ScanAsync(Guid.NewGuid(), server.Origin + "/slow");

        // The watchdog uses cancellation so it cannot be mistaken for the expected timeout.
        using var watchdog = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await Assert.ThrowsAsync<System.TimeoutException>(() => task.WaitAsync(watchdog.Token));
        Assert.True(server.SlowRequestStarted.Task.IsCompletedSuccessfully);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Navigation_CanBeCancelledWhileWaitingForResponse(bool fetchPolicy)
    {
        await using var server = new PolicyTestServer();
        using var cancellation = new CancellationTokenSource();
        var task = fetchPolicy
            ? (Task)new PrivacyPolicyFetcher(Playwright.CreateAsync, server.IsAllowedAsync)
                .FetchAsync(Guid.NewGuid(), server.Origin + "/slow", cancellation.Token)
            : new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync)
                .ScanAsync(Guid.NewGuid(), server.Origin + "/slow", cancellation.Token);

        // Cancel only once Chromium has reached the server, not before launch.
        try
        {
            await server.SlowRequestStarted.Task.WaitAsync(TimeSpan.FromSeconds(15));
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => task.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            cancellation.Cancel();
            try { await task; } catch (OperationCanceledException) { }
        }
    }

    [Fact]
    public async Task Fetch_ReportsConnectionFailure()
    {
        await using var server = new PolicyTestServer();
        var fetcher = new PrivacyPolicyFetcher(Playwright.CreateAsync, server.IsAllowedAsync);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            fetcher.FetchAsync(Guid.NewGuid(), server.Origin + "/disconnect"));
    }

    [Theory]
    [InlineData("/", PolicyDetectionStatus.Found, PolicyRetrievalStatus.Succeeded)]
    [InlineData("/english", PolicyDetectionStatus.Found, PolicyRetrievalStatus.Succeeded)]
    [InlineData("/missing", PolicyDetectionStatus.NotDetected, PolicyRetrievalStatus.NotAttempted)]
    [InlineData("/broken", PolicyDetectionStatus.Found, PolicyRetrievalStatus.Failed)]
    public async Task Worker_StoresRealPolicyOutcome_BeforePublishingCompleted(
        string path, PolicyDetectionStatus detection, PolicyRetrievalStatus retrieval)
    {
        await using var server = new PolicyTestServer();
        var queue = new InMemoryScanQueue();
        var states = new InMemoryScanStateStore();
        var policies = new InMemoryPrivacyPolicyStore();
        var notifier = new StoredResultNotifier(policies);
        var services = new ServiceCollection();
        services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
        services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
        services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
        services.AddLogging();
        services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
        services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
        services.AddScoped<RejectComparisonService>();
        services.AddScoped<AcceptComparisonService>();
        // Match the observation-store dependencies used by ScanWorker.
        services.AddSingleton<ICookieObservationStore, InMemoryCookieObservationStore>();
        services.AddSingleton<INetworkObservationStore, InMemoryNetworkObservationStore>();
        services.AddSingleton<IScanQueue>(queue);
        services.AddSingleton<IScanStateStore>(states);
        services.AddSingleton<IPrivacyPolicyStore>(policies);
        services.AddSingleton<IScanStatusNotifier>(notifier);
        services.AddScoped<IWebsiteScanner>(_ => new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync));
        services.AddScoped<IPrivacyPolicyLocator, PrivacyPolicyLocator>();
        services.AddScoped<IPrivacyPolicyFetcher>(_ =>
            new PrivacyPolicyFetcher(Playwright.CreateAsync, server.IsAllowedAsync));
        services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
        services.AddScoped<PrivacyPolicyService>();
        services.AddScoped<PrivacyPolicyRulesEngine>();
        services.AddFormServices();
        services.AddScoped<ConsentAnalyzer>();
        services.AddSingleton<IFindingStore, InMemoryFindingStore>();
        services.AddSingleton<ScanWorker>();
        services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();

        await using var provider = services.BuildServiceProvider();
        var worker = provider.GetRequiredService<ScanWorker>();
        var id = Guid.NewGuid();
        var url = server.Origin + path;
        states.Add(new ScanState { Id = id, Url = url, Status = ScanStatus.Queued });
        await queue.EnqueueAsync(new ScanJob(id, url));

        try
        {
            await worker.StartAsync(CancellationToken.None);
            var failedState = states.Get(id);
            var errorMessage = failedState?.ErrorMessage;
            var (status, result) = await notifier.Terminal.Task.WaitAsync(TimeSpan.FromSeconds(30));
            //Assert.Equal(ScanStatus.Completed, status);
            var finalState = states.Get(id);
        Assert.Equal(ScanStatus.Completed, finalState!.Status);
            Assert.Equal(ScanStatus.Completed, states.Get(id)!.Status);
            Assert.NotNull(finalState.CookieInformationObservation);
            Assert.Equal(path == "/" ? CookieInformationDetectionStatus.Found : CookieInformationDetectionStatus.NotDetected,
                finalState.CookieInformationObservation.DetectionStatus);
            Assert.Equal(path == "/" ? server.Origin + "/kakor" : null,
                finalState.CookieInformationObservation.InformationUrl);
            // This snapshot was taken inside the terminal status notification.
            Assert.NotNull(result);
            Assert.Equal(id, result.Observation.ScanId);
            Assert.Equal(detection, result.Observation.DetectionStatus);
            Assert.Equal(retrieval, result.Observation.RetrievalStatus);
            if (retrieval == PolicyRetrievalStatus.Succeeded)
            {
                Assert.NotNull(result.Content);
                Assert.Equal(result.Observation.Id, result.Content.ObservationId);
                Assert.Contains("thirty days", result.Content.Text);
                Assert.Equal(server.Origin + "/policy", result.Content.FinalUrl);
            }
            else
            {
                Assert.Null(result.Content);
                if (retrieval == PolicyRetrievalStatus.Failed)
                {
                    Assert.Equal(server.Origin + "/error", result.Observation.PolicyUrl);
                    Assert.False(string.IsNullOrWhiteSpace(result.Observation.ErrorMessage));
                }
            }
        }
        finally
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await worker.StopAsync(stop.Token);
        }
    }

    // The allowed test site redirects to a second loopback server which is blocked.
    // Checking received requests proves blocking happened before accessing the target.
    [Theory]
    [InlineData(false, "/blocked-redirect")]
    [InlineData(true, "/blocked-redirect")]
    [InlineData(false, "/redirect-chain")]
    [InlineData(true, "/redirect-chain")]
    public async Task Navigation_BlocksInternalRedirectBeforeAccess(bool fetchPolicy, string path)
    {
        await using var blocked = new PolicyTestServer();
        await using var source = new PolicyTestServer();
        source.RedirectDestination = blocked.Origin + "/policy";
        var url = source.Origin + path;
        if (fetchPolicy)
            await Assert.ThrowsAsync<HttpRequestException>(() =>
                new PrivacyPolicyFetcher(Playwright.CreateAsync, source.IsAllowedAsync)
                    .FetchAsync(Guid.NewGuid(), url));
        else
            await Assert.ThrowsAsync<PlaywrightException>(() =>
                new WebsiteScanner(new PrivacyPolicyLocator(), source.IsAllowedAsync)
                    .ScanAsync(Guid.NewGuid(), url));
        Assert.Contains("/blocked-redirect", source.ReceivedPaths);
        Assert.Empty(blocked.ReceivedPaths);
    }

    [Fact]
    public async Task Service_PreservesScannerObservation_WhenPolicyAddressIsBlocked()
    {
        await using var blocked = new PolicyTestServer();
        await using var source = new PolicyTestServer();
        source.RedirectDestination = blocked.Origin + "/policy";
        var id = Guid.NewGuid();
        var result = await new WebsiteScanner(new PrivacyPolicyLocator(), source.IsAllowedAsync)
            .ScanAsync(id, source.Origin + "/blocked-policy");
        var observation = Assert.IsType<PrivacyPolicyObservation>(result.PrivacyPolicyObservation);
        var context = new ScanAnalysisContext { ScanId = id };
        var service = new PrivacyPolicyService(new PrivacyPolicyLocator(),
            new PrivacyPolicyFetcher(Playwright.CreateAsync, source.IsAllowedAsync), new PrivacyPolicyAnalyzer());
        await service.ProcessAsync(context, observation);
        Assert.Same(observation, context.PolicyObservation);
        Assert.Equal(PolicyDetectionStatus.Found, observation.DetectionStatus);
        Assert.Equal(PolicyRetrievalStatus.Failed, observation.RetrievalStatus);
        Assert.Equal(source.RedirectDestination, observation.PolicyUrl);
        Assert.False(string.IsNullOrWhiteSpace(observation.ErrorMessage));
        Assert.Empty(blocked.ReceivedPaths);
    }

    private sealed class StoredResultNotifier(IPrivacyPolicyStore store) : IScanStatusNotifier
    {
        public TaskCompletionSource<(ScanStatus Status, PrivacyPolicyResult? Result)> Terminal { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task NotifyStatusChangedAsync(Guid scanId, ScanStatus status, string? errorMessage,
            CancellationToken cancellationToken = default)
        {
            if (status is ScanStatus.Completed or ScanStatus.Failed)
                Terminal.TrySetResult((status, store.Get(scanId)));
            return Task.CompletedTask;
        }
    }
}
