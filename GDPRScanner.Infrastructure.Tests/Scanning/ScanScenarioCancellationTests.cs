using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.Enums;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Tests.TestSupport;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

// Use a real browser and a local test page to verify cancellation in baseline, Reject and Accept.
public class ScanScenarioCancellationTests
{
    [Theory]
    [InlineData("baseline")]
    [InlineData("reject")]
    [InlineData("accept")]
    public async Task Cancellation_PropagatesFromScenario_AndClosesOwnedBrowser(string phase)
    {
        await using var server = new PolicyTestServer();
        // Signal precisely when the selected scenario starts, so cancellation does not depend on a fixed delay.
        var entered = new TaskCompletionSource<IBrowser>(TaskCreationOptions.RunContinuationsAsynchronously);
        var consent = new Mock<IConsentPageScanner>();
        var reject = new Mock<IRejectPageScanner>();
        var accept = new Mock<IAcceptPageScanner>();
        var detectionCount = 0;
        var phases = new List<ScanPhase>();
        var progress = new Mock<IScanProgressReporter>();
        progress.Setup(x => x.ReportAsync(It.IsAny<ScanPhase>(), It.IsAny<CancellationToken>()))
            .Returns((ScanPhase current, CancellationToken _) => { phases.Add(current); return Task.CompletedTask; });
        async Task Hold(IPage page, CancellationToken token)
        {
            entered.TrySetResult(page.Context.Browser!);
            // Match real scenario operations: cancellation stops waiting, session cleanup closes the browser.
            await page.WaitForTimeoutAsync(30_000).WaitAsync(token);
        }
        consent.Setup(x => x.ScanPageAsync(It.IsAny<Guid>(), It.IsAny<IPage>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid id, IPage page, CancellationToken token) =>
            {
                if (++detectionCount == 1 && phase == "baseline") await Hold(page, token);
                return new ConsentScanResult
                {
                    Observation = new ConsentObservation
                    { ScanId = id, SourcePageUrl = page.Url, DetectionStatus = ConsentDetectionStatus.NotDetected }
                };
            });
        reject.Setup(x => x.ScanAsync(It.IsAny<IPage>(), It.IsAny<ConsentScanResult>(), It.IsAny<CancellationToken>()))
            .Returns(async (IPage page, ConsentScanResult _, CancellationToken token) =>
            {
                if (phase == "reject") await Hold(page, token);
                return new RejectScanResult { Status = RejectScenarioStatus.ControlMissing };
            });
        accept.Setup(x => x.ScanAsync(It.IsAny<IPage>(), It.IsAny<ConsentScanResult>(), It.IsAny<CancellationToken>()))
            .Returns(async (IPage page, ConsentScanResult _, CancellationToken token) =>
            {
                if (phase == "accept") await Hold(page, token);
                return new AcceptScanResult { Status = AcceptScenarioStatus.ControlMissing };
            });
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync,
            consentScanner: consent.Object, rejectScanner: reject.Object, acceptPageScanner: accept.Object, progress: progress.Object);
        using var cts = new CancellationTokenSource();
        var scan = scanner.ScanAsync(Guid.NewGuid(), server.Origin, cts.Token);
        try
        {
            var browser = await entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scan.WaitAsync(TimeSpan.FromSeconds(12)));
            // Returning cancellation is not enough: the owned browser must also be closed.
            Assert.False(browser.IsConnected);
            Assert.Equal(ScanPhase.StartingBrowser, phases.First());
            Assert.Contains(ScanPhase.Baseline, phases);
            Assert.Contains(ScanPhase.ConsentDetection, phases);
            if (phase == "reject") Assert.Contains(ScanPhase.Reject, phases);
            if (phase == "accept") Assert.Contains(ScanPhase.Accept, phases);
            Assert.Equal(ScanPhase.ClosingBrowser, phases.Last());
        }
        finally
        {
            cts.Cancel();
            try { await scan.WaitAsync(TimeSpan.FromSeconds(12)); }
            catch (OperationCanceledException) { }
        }
    }
}
