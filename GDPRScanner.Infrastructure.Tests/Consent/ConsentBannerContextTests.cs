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
