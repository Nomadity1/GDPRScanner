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
public class FormScanTimeoutTests
{
    [Fact]
    public async Task FormsCanFinishWhileUnrelatedBackgroundRequestsContinue()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/ping"] = "ok";
        server.HtmlPages["/"] = """
            <a href="#privacy">Privacy Policy</a>
            <script>
                setInterval(() => fetch('/ping'), 100);
                setTimeout(() => document.body.insertAdjacentHTML('beforeend',
                    '<form><label for="email">Email</label><input id="email" type="email" name="email"></form>'), 350);
            </script>
            """;
        var formScanner = new GDPRScanner.Infrastructure.Scanning.Forms.PlaywrightFormScanner(
            new GDPRScanner.Application.Services.Forms.FormFieldClassifier());
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync,
            consentScanner: Detector().Object, playwrightFormScanner: formScanner, formBudget: TimeSpan.FromSeconds(2));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/", deadline.Token);

        Assert.Equal(FormScanStatus.Completed, result.FormStatus);
        var form = Assert.Single(result.FormObservations);
        var field = Assert.Single(form.FieldObservations);
        Assert.Equal("email", field.FieldName);
        Assert.Equal("Email", field.Label);
        Assert.Equal(GDPRScanner.Domain.Enums.Forms.FormFieldCategory.Email, field.Category);
    }

    [Theory]
    [InlineData("timeout", FormScanStatus.TimedOut)]
    [InlineData("failure", FormScanStatus.Failed)]
    [InlineData("completed", FormScanStatus.Completed)]
    public async Task FormOutcome_DoesNotDiscardPolicyOrConsentResults(string outcome, FormScanStatus expected)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = """
            <form><input name="email"></form><a href="#privacy">Privacy Policy</a>
            <script>document.cookie = 'baseline=1; path=/';</script>
            """;
        var consent = Detector();
        IPage? formPage = null;
        var forms = new Mock<IPlaywrightFormScanner>();
        forms.Setup(value => value.ScanPageAsync(It.IsAny<Guid>(), It.IsAny<IPage>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid _, IPage page, string _, CancellationToken _) =>
            {
                formPage = page;
                await page.EvaluateAsync("document.cookie = 'form-only=1; path=/'");
                if (outcome == "failure") throw new PlaywrightException("Controlled form failure");
                // Simulate a browser operation that does not directly observe the form token.
                if (outcome == "timeout") await page.WaitForTimeoutAsync(30_000);
                return (IReadOnlyList<FormObservation>)Array.Empty<FormObservation>();
            });
        var reject = new Mock<IRejectPageScanner>();
        reject.Setup(value => value.ScanAsync(It.IsAny<IPage>(), It.IsAny<ConsentScanResult>(), It.IsAny<CancellationToken>()))
            .Returns((IPage _, ConsentScanResult _, CancellationToken _) =>
            {
                Assert.NotNull(formPage);
                Assert.True(formPage.IsClosed);
                return Task.FromResult(new RejectScanResult { Status = RejectScenarioStatus.ControlMissing });
            });
        var accept = new Mock<IAcceptPageScanner>();
        accept.Setup(value => value.ScanAsync(It.IsAny<IPage>(), It.IsAny<ConsentScanResult>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AcceptScanResult { Status = AcceptScenarioStatus.ControlMissing });
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync,
            consentScanner: consent.Object, rejectScanner: reject.Object, acceptPageScanner: accept.Object,
            playwrightFormScanner: forms.Object, formBudget: TimeSpan.FromSeconds(2));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/", deadline.Token);

        Assert.Equal(expected, result.FormStatus);
        Assert.Empty(result.FormObservations);
        Assert.Equal(PolicyDetectionStatus.Found, result.PrivacyPolicyObservation?.DetectionStatus);
        Assert.Equal(RejectScenarioStatus.ControlMissing, result.RejectResult?.Status);
        Assert.Equal(AcceptScenarioStatus.ControlMissing, result.AcceptResult?.Status);
        Assert.Contains(result.CookieObservations, cookie => cookie.Name == "baseline");
        Assert.DoesNotContain(result.CookieObservations, cookie => cookie.Name == "form-only");
        Assert.True(formPage?.IsClosed);
        reject.Verify(value => value.ScanAsync(It.IsAny<IPage>(), It.IsAny<ConsentScanResult>(), It.IsAny<CancellationToken>()), Times.Once);
        accept.Verify(value => value.ScanAsync(It.IsAny<IPage>(), It.IsAny<ConsentScanResult>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UserCancellationDuringForms_StillCancelsWholeScanAndClosesBrowser()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/"] = "<form><input></form><a href='#privacy'>Privacy Policy</a>";
        var entered = new TaskCompletionSource<IBrowser>(TaskCreationOptions.RunContinuationsAsynchronously);
        var forms = new Mock<IPlaywrightFormScanner>();
        forms.Setup(value => value.ScanPageAsync(It.IsAny<Guid>(), It.IsAny<IPage>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid _, IPage page, string _, CancellationToken token) =>
            {
                entered.TrySetResult(page.Context.Browser!);
                await page.WaitForTimeoutAsync(30_000).WaitAsync(token);
                return (IReadOnlyList<FormObservation>)Array.Empty<FormObservation>();
            });
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync,
            consentScanner: Detector().Object, playwrightFormScanner: forms.Object);
        using var cancellation = new CancellationTokenSource();
        var scan = scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/", cancellation.Token);
        try
        {
            var browser = await entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scan.WaitAsync(TimeSpan.FromSeconds(12)));
            Assert.False(browser.IsConnected);
        }
        finally { cancellation.Cancel(); }
    }

    private static Mock<IConsentPageScanner> Detector()
    {
        var consent = new Mock<IConsentPageScanner>();
        consent.Setup(value => value.ScanPageAsync(It.IsAny<Guid>(), It.IsAny<IPage>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, IPage _, CancellationToken _) => Task.FromResult(new ConsentScanResult
            {
                Observation = new ConsentObservation { ScanId = id, DetectionStatus = ConsentDetectionStatus.NotDetected }
            }));
        return consent;
    }
}
