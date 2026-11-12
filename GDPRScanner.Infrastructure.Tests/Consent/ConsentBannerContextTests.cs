using GDPRScanner.Infrastructure.Tests.TestSupport;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Domain.Enums.Consent;
using Microsoft.Extensions.Logging.Abstractions;

namespace GDPRScanner.Infrastructure.Tests.Consent;

public class ConsentBannerContextTests
{
    [Theory]
    [InlineData("<div class='cookie-info'>We use cookies.</div>")]
    [InlineData("<article id='cookie-policy'><h1>Cookie policy</h1><p>We use cookies.</p></article>")]
    [InlineData("<article id='cookie-policy'><p>By continuing to browse this website, you agree to cookies.</p></article>")]
    [InlineData("<footer class='cookie-info'>Read about cookies.<a href='/policy'>Privacy policy</a></footer>")]
    [InlineData("<a id='cookie-settings' href='/policy'>Cookie settings</a>")]
    [InlineData("<button class='cookie-settings'>Cookie settings</button>")]
    public async Task InformationalContent_IsNotReportedAsBanner(string content)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/context"] = "<!doctype html><html><body>" + content + "</body></html>";
        var scanner = new ConsentScanner(NullLogger<ConsentScanner>.Instance, server.IsAllowedAsync);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/context", timeout.Token);

        Assert.Equal(ConsentDetectionStatus.NotDetected, result.Observation.DetectionStatus);
        Assert.Null(result.Observation.ErrorMessage);
    }

    [Theory]
    [InlineData("<div role='dialog'>We use cookies.</div>", false)]
    [InlineData("<div id='cookie-banner'>We use cookies.</div>", false)]
    [InlineData("<div class='consent-box'>We use cookies.<button>Settings</button></div>", false)]
    [InlineData("<div class='consent-box'>We use cookies.<button>Accept all</button></div>", true)]
    public async Task BannerContext_IsDetectedEvenWithoutBothControls(string banner, bool accept)
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/context"] = "<!doctype html><html><body>" + banner + "</body></html>";
        var scanner = new ConsentScanner(NullLogger<ConsentScanner>.Instance, server.IsAllowedAsync);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/context", timeout.Token);

        Assert.Equal(ConsentDetectionStatus.Detected, result.Observation.DetectionStatus);
        Assert.Equal(accept, result.Observation.AcceptControlDetected);
        Assert.False(result.Observation.RejectControlDetected);
    }

    [Theory]
    [InlineData("Om du fortsätter använda webbplatsen antar vi att du godkänner", true)]
    [InlineData("Om du fortsätter att använda denna webbplats\nkommer vi att anta att du godkänner detta.", true)]
    [InlineData("Genom fortsatt användning godkänner du cookies.", true)]
    [InlineData("By continuing to browse this website, you agree to our use of cookies.", true)]
    [InlineData("Continued browsing constitutes consent to cookies.", true)]
    [InlineData("Du kan fortsätta använda webbplatsen utan att godkänna cookies.", false)]
    [InlineData("Om du fortsätter utan att godkänna cookies kan du fortfarande använda webbplatsen.", false)]
    [InlineData("If you continue browsing, we do not assume that you accept cookies.", false)]
    [InlineData("By continuing to use this website, you agree to our terms of service.", false)]
    [InlineData("Continue. Accept cookies.", false)]
    public void PassiveWording_MatchesAStatementAboutContinuedUse(string sentence, bool expected)
    {
        Assert.Equal(expected ? sentence.Replace('\n', ' ') : null, PassiveConsentWording.Find(sentence));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PassiveWording_IsCapturedIndependentlyOfDirectControls(bool hasDirectControls)
    {
        const string wording = "Om du fortsätter att använda denna webbplats kommer vi att anta att du godkänner detta.";
        var controls = hasDirectControls
            ? "<button>Acceptera alla</button><button>Avvisa alla</button><button>Cookieinställningar</button>"
            : "<button>Ok</button><button aria-label='Stäng'>×</button>";
        await using var server = new PolicyTestServer();
        server.HtmlPages["/passive-wording"] = $"""
            <!doctype html><html><body>
            <div role="dialog"><p>Vi använder cookies. {wording}</p>{controls}</div>
            </body></html>
            """;

        var scanner = new ConsentScanner(NullLogger<ConsentScanner>.Instance, server.IsAllowedAsync);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/passive-wording", timeout.Token);

        Assert.Equal(ConsentDetectionStatus.Detected, result.Observation.DetectionStatus);
        Assert.Equal(hasDirectControls, result.Observation.AcceptControlDetected);
        Assert.Equal(hasDirectControls, result.Observation.RejectControlDetected);
        Assert.Equal(hasDirectControls, result.Observation.SettingsControlDetected);
        Assert.True(result.Observation.PassiveConsentWordingDetected);
        Assert.Equal(wording, result.Observation.PassiveConsentWordingText);
    }

    [Fact]
    public async Task CookieInformationBeforeBanner_DoesNotHideBannerControls()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/context"] = """
            <!doctype html><html><body>
            <div class="cookie-info">We use cookies.</div>
            <div role="dialog">We use cookies.<button>Accept all</button><button>Reject all</button></div>
            </body></html>
            """;
        var scanner = new ConsentScanner(NullLogger<ConsentScanner>.Instance, server.IsAllowedAsync);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/context", timeout.Token);

        Assert.True(result.Observation.AcceptControlDetected);
        Assert.True(result.Observation.RejectControlDetected);
    }
}
