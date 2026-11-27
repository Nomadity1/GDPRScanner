using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Abstractions.Forms;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Tests.TestSupport;
using GDPRScanner.Shared.Enums;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

[Trait("Category", "BrowserIntegration")]
public class WebsiteScannerProgressTests
{
    [Fact]
    public async Task ReportsFormSearchAfterFindingFooterPolicyLink()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = """
            <html><body><form><input name="email"></form>
            <footer><a href="#privacy">Behandling av personuppgifter</a></footer></body></html>
            """;
        var phases = new List<ScanPhase>();
        var progress = new Mock<IScanProgressReporter>();
        progress.Setup(value => value.ReportAsync(It.IsAny<ScanPhase>(), It.IsAny<CancellationToken>()))
            .Returns((ScanPhase phase, CancellationToken _) => { phases.Add(phase); return Task.CompletedTask; });
        var consent = new Mock<IConsentPageScanner>();
        consent.Setup(value => value.ScanPageAsync(It.IsAny<Guid>(), It.IsAny<IPage>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, IPage _, CancellationToken _) => Task.FromResult(new ConsentScanResult
            {
                Observation = new ConsentObservation { ScanId = id, DetectionStatus = ConsentDetectionStatus.NotDetected }
            }));
        var formSearchStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishFormSearch = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var forms = new Mock<IPlaywrightFormScanner>();
        forms.Setup(value => value.ScanPageAsync(It.IsAny<Guid>(), It.IsAny<IPage>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid _, IPage _, string _, CancellationToken token) =>
            {
                formSearchStarted.TrySetResult();
                await finishFormSearch.Task.WaitAsync(token);
                return (IReadOnlyList<FormObservation>)Array.Empty<FormObservation>();
            });
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync,
            consentScanner: consent.Object, playwrightFormScanner: forms.Object, progress: progress.Object);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var scan = scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/", deadline.Token);
        try
        {
            await formSearchStarted.Task.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Equal(ScanPhase.ScanningForms, phases.Last());
            Assert.True(phases.IndexOf(ScanPhase.PolicyLinkDetection) < phases.IndexOf(ScanPhase.ScanningForms));
        }
        finally
        {
            finishFormSearch.TrySetResult();
        }
        var result = await scan;
        Assert.Equal(PolicyDetectionStatus.Found, result.PrivacyPolicyObservation?.DetectionStatus);
        Assert.Equal("Behandling av personuppgifter", result.PrivacyPolicyObservation?.MatchedLinkText);
    }
}
