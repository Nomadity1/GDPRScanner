using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Application.Services.Network;

using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Enums.Consent;

using GDPRScanner.Infrastructure.Domains;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Tests.TestSupport;

using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Tests.Consent;

/// <summary>
/// Exercises settings rejection in a real browser against controlled Cookiebot-style pages.
/// Verifies category state, direct-control priority, evidence collection and refusal to save uncertain selections.
/// No test contacts a public website or depends on a provider script.
/// </summary>
public class CookiebotRejectSettingsTests
{
    private const string Prefix = "CybotCookiebotDialogBodyLevelButton";
    private static ConsentScanResult Detected(string? direct = null) => new()
    {
        Observation = new ConsentObservation { DetectionStatus = ConsentDetectionStatus.Detected, RejectControlDetected = direct is not null },
        RejectSelector = direct
    };

    private static string Banner(bool enabled = true, bool settingsClosed = false, string saveName = "Tillåt urval") => $$"""
        <div id="CybotCookiebotDialog" role="dialog">
          <p>Denna webbplats använder cookies</p>
          <button id="CybotCookiebotDialogBodyLevelButtonCustomize" onclick="document.querySelector('#categories').hidden=false">Anpassa</button>
          <div id="categories" {{(settingsClosed ? "hidden" : "")}}>
            <input type="checkbox" id="{{Prefix}}Necessary" checked disabled aria-label="Nödvändiga">
            <input type="checkbox" id="{{Prefix}}Preferences" {{(enabled ? "checked" : "")}} aria-label="Inställningar">
            <input type="checkbox" id="{{Prefix}}Statistics" {{(enabled ? "checked" : "")}} aria-label="Statistik">
            <input type="checkbox" id="{{Prefix}}Marketing" {{(enabled ? "checked" : "")}} aria-label="Marknadsföring">
          </div>
          <button id="save" onclick="saveChoice()">{{saveName}}</button>
          <button id="accept" onclick="document.body.dataset.accepted='yes'">Tillåt alla</button>
        </div>
        <script>
          document.body.dataset.changes='0';
          document.querySelectorAll('input').forEach(e=>e.addEventListener('change',()=>{
            document.body.dataset.changes=String(Number(document.body.dataset.changes)+1);
          }));
          function saveChoice(){
            const inputs=[...document.querySelectorAll('#categories input:not(:disabled)')];
            document.body.dataset.saved=inputs.every(e=>!e.checked)?'rejected':'accepted';
            document.cookie='choice=rejected; path=/';
            fetch('/choice-recorded');
          }
        </script>
        """;

    private static async Task WithPage(string body, Func<IPage, Task> test)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/settings"] = "<!doctype html><meta charset='utf-8'><body>" + body + "</body>";
        server.HtmlPages["/choice-recorded"] = "ok";
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        await using var context = await browser.NewContextAsync();
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(10_000);
        await page.GotoAsync(server.Origin + "/settings");
        await test(page);
    }

    [Theory]
    [InlineData(false, "Tillåt urval")]
    [InlineData(true, "Allow selection")]
    [InlineData(false, "Avvisa")]
    public async Task Scan_SettingsFlow_DisablesOptionalCategoriesAndComparesEvidence(bool closed, string saveName)
    {
        await WithPage(Banner(settingsClosed: closed, saveName: saveName), async page =>
        {
            var result = await new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).ScanAsync(page, Detected());
            Assert.Equal(RejectScenarioStatus.Completed, result.Status);
            Assert.Equal(RejectionMethod.SettingsFlow, result.RejectionMethod);
            Assert.Equal("rejected", await page.Locator("body").GetAttributeAsync("data-saved"));
            Assert.Null(await page.Locator("body").GetAttributeAsync("data-accepted"));
            Assert.True(await page.Locator("#" + Prefix + "Necessary").IsCheckedAsync());
            Assert.False(await page.Locator("#" + Prefix + "Necessary").IsEnabledAsync());
            Assert.Equal("3", await page.Locator("body").GetAttributeAsync("data-changes"));
            Assert.All(result.Cookies, c => Assert.Equal(ConsentState.Rejected, c.ConsentState));
            Assert.Contains(result.Cookies, c => c.Name == "choice");
            Assert.Contains(result.NetworkRequests, r => r.RequestUrl.EndsWith("/choice-recorded") && r.ConsentState == ConsentState.Rejected);
            var comparison = new RejectComparisonService().Compare([], [], result);
            Assert.NotNull(comparison);
            Assert.Contains(comparison.AddedCookies, c => c.Name == "choice");
        });
    }

    [Fact]
    public async Task Scan_AlreadyDisabled_DoesNotToggleCategoriesOn()
    {
        await WithPage(Banner(enabled: false), async page =>
        {
            var result = await new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).ScanAsync(page, Detected());
            Assert.Equal(RejectScenarioStatus.Completed, result.Status);
            Assert.Equal("0", await page.Locator("body").GetAttributeAsync("data-changes"));
            Assert.Equal("rejected", await page.Locator("body").GetAttributeAsync("data-saved"));
        });
    }

    [Fact]
    public async Task Scan_DirectRejectTakesPriority_LeavesSettingsUntouched()
    {
        await WithPage(Banner() + "<button id='direct' onclick=\"document.body.dataset.direct='yes'\">Reject all</button>", async page =>
        {
            var result = await new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).ScanAsync(page, Detected("#direct"));
            Assert.Equal(RejectScenarioStatus.Completed, result.Status);
            Assert.Equal(RejectionMethod.DirectControl, result.RejectionMethod);
            Assert.Equal("yes", await page.Locator("body").GetAttributeAsync("data-direct"));
            Assert.Null(await page.Locator("body").GetAttributeAsync("data-saved"));
            Assert.Equal("0", await page.Locator("body").GetAttributeAsync("data-changes"));
        });
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("missing-category")]
    [InlineData("extra-category")]
    [InlineData("necessary-off")]
    [InlineData("necessary-editable")]
    public async Task Scan_UnsupportedStructure_DoesNotSaveOrAccept(string scenario)
    {
        var html = Banner();
        if (scenario == "unknown") html = html.Replace("id=\"CybotCookiebotDialog\"", "id=\"other-cookie-dialog\"");
        if (scenario == "missing-category") html = html.Replace(Prefix + "Marketing", "unknown-category");
        if (scenario == "extra-category") html = html.Replace("<div id=\"categories\"", "<input type='checkbox' id='unexpected' checked><div id=\"categories\"");
        if (scenario == "necessary-off") html = html.Replace("checked disabled", "disabled");
        if (scenario == "necessary-editable") html = html.Replace("checked disabled", "checked");
        await WithPage(html, async page =>
        {
            var result = await new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).ScanAsync(page, Detected());
            Assert.Equal(RejectScenarioStatus.SettingsUnsupported, result.Status);
            Assert.Equal(RejectionMethod.None, result.RejectionMethod);
            Assert.Null(await page.Locator("body").GetAttributeAsync("data-saved"));
            Assert.Null(await page.Locator("body").GetAttributeAsync("data-accepted"));
            Assert.Null(new RejectComparisonService().Compare([], [], result));
        });
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("reenabled")]
    [InlineData("ambiguous-save")]
    public async Task Scan_UnconfirmedSelection_DoesNotSave(string scenario)
    {
        var html = Banner();
        if (scenario == "disabled") html += "<script>document.getElementById('" + Prefix + "Marketing').disabled=true;</script>";
        if (scenario == "reenabled") html += "<script>document.querySelectorAll('input:not(:disabled)').forEach(e=>e.addEventListener('change',()=>{e.checked=true}));</script>";
        if (scenario == "ambiguous-save") html = html.Replace("<button id=\"accept\"", "<button onclick='saveChoice()'>Save selection</button><button id=\"accept\"");
        await WithPage(html, async page =>
        {
            var result = await new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).ScanAsync(page, Detected());
            Assert.Equal(RejectScenarioStatus.InteractionFailed, result.Status);
            Assert.Equal(RejectionMethod.None, result.RejectionMethod);
            Assert.Null(await page.Locator("body").GetAttributeAsync("data-saved"));
            Assert.Empty(result.Cookies);
        });
    }

    [Fact]
    public async Task Scan_CoveredSettingsControl_ReturnsFailureWithoutSaving()
    {
        await WithPage(Banner(settingsClosed: true) + "<div style='position:fixed;inset:0;z-index:999'>Overlay</div>", async page =>
        {
            var result = await new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).ScanAsync(page, Detected());
            Assert.Equal(RejectScenarioStatus.InteractionFailed, result.Status);
            Assert.Equal(RejectionMethod.None, result.RejectionMethod);
            Assert.Null(await page.Locator("body").GetAttributeAsync("data-saved"));
        });
    }


    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Scan_KnownHiddenMirrors_MustAlsoBeDisabledBeforeSaving(bool synchronized)
    {
        var mirrors = string.Join("", new[] { "Necessary", "Preferences", "Statistics", "Marketing" }.Select(name =>
            $"<input style='display:none' type='checkbox' role='switch' id='{Prefix}{name}Inline' checked {(name == "Necessary" ? "disabled" : "")}>"));
        var html = Banner().Replace("<div id=\"categories\"", mirrors + "<div id=\"categories\"");
        if (synchronized)
            html += "<script>document.querySelectorAll('#categories input').forEach(e=>e.addEventListener('change',()=>document.getElementById(e.id+'Inline').checked=e.checked));</script>";
        await WithPage(html, async page =>
        {
            var result = await new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).ScanAsync(page, Detected());
            Assert.Equal(synchronized ? RejectScenarioStatus.Completed : RejectScenarioStatus.InteractionFailed, result.Status);
            Assert.Equal(synchronized ? "rejected" : null, await page.Locator("body").GetAttributeAsync("data-saved"));
        });
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WebsiteScan_SettingsSuccessOrFailure_PreservesBeforeConsentAndDoesNotCrash(bool fail)
    {
        await using var server = new PolicyTestServer();
        var body = Banner();
        if (fail) body += "<script>document.getElementById('" + Prefix + "Marketing').disabled=true;</script>";
        server.HtmlPages["/scan"] = "<!doctype html><meta charset='utf-8'><body>" + body + "</body>";
        server.HtmlPages["/choice-recorded"] = "ok";
        var result = await new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync)
            .ScanAsync(Guid.NewGuid(), server.Origin + "/scan");
        Assert.NotNull(result.RejectResult);
        Assert.NotNull(result.ConsentObservation);
        Assert.False(result.ConsentObservation.RejectControlDetected);
        Assert.Equal(fail ? RejectScenarioStatus.InteractionFailed : RejectScenarioStatus.Completed, result.RejectResult.Status);
        Assert.Equal(fail ? RejectionMethod.None : RejectionMethod.SettingsFlow, result.RejectResult.RejectionMethod);
        Assert.All(result.CookieObservations, c => Assert.Equal(ConsentState.BeforeConsent, c.ConsentState));
        Assert.All(result.NetworkRequestObservations, r => Assert.Equal(ConsentState.BeforeConsent, r.ConsentState));
        Assert.DoesNotContain(result.CookieObservations, c => c.Name == "choice");
        Assert.NotEmpty(result.NetworkRequestObservations);
        if (!fail) Assert.Contains(result.RejectResult.Cookies, c => c.Name == "choice");
    }

    [Fact]
    public async Task Scan_Cancelled_PropagatesCancellation()
    {
        await WithPage(Banner(), async page =>
        {
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new RejectPageScanner(new CookiePartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver()))).ScanAsync(page, Detected(), cancellation.Token));
            Assert.Null(await page.Locator("body").GetAttributeAsync("data-saved"));
        });
    }
}
