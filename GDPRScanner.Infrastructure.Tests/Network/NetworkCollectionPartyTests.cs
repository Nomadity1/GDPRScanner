using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Application.Services.Network;

using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Network;

using GDPRScanner.Infrastructure.Domains;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Infrastructure.Scanning.Network;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Tests.TestSupport;

using Microsoft.Playwright;

using Moq;

namespace GDPRScanner.Infrastructure.Tests.Network;

public class NetworkCollectionPartyTests
{
    private const string MainUrl = "https://shop.example.co.uk/final";
    private const string FirstUrl = "https://api.example.co.uk/data?version=2";
    private const string ThirdUrl = "https://api.other.org/data";

    [Theory]
    [InlineData(ConsentState.BeforeConsent)]
    [InlineData(ConsentState.Rejected)]
    [InlineData(ConsentState.Accepted)]
    public async Task Collection_ClassifiesFrameRequestsAgainstMainPage_AndPreservesRepeatedRequests(ConsentState state)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        await using var context = await browser.NewContextAsync();
        await context.RouteAsync("**/*", async route =>
        {
            var body = route.Request.Url == MainUrl
                ? """
                    <html><body>
                    <button id="reject" onclick="frames[0].postMessage('collect','*')">Reject all</button>
                    <button id="accept" onclick="frames[0].postMessage('collect','*')">Accept all</button>
                    <script src="https://cdn.example.co.uk/script.js"></script>
                    <iframe src="https://frame.other.org/"></iframe>
                    </body></html>
                    """
                : route.Request.Url == "https://frame.other.org/"
                    ? """
                        <html><body><script>
                        function collect() {
                            fetch('https://api.example.co.uk/data?version=2');
                            fetch('https://api.example.co.uk/data?version=2');
                            fetch('https://api.other.org/data');
                        }
                        addEventListener('message', collect);
                        collect();
                        </script></body></html>
                        """
                    : "";
            await route.FulfillAsync(new RouteFulfillOptions
            {
                ContentType = route.Request.ResourceType == "script" ? "application/javascript" : "text/html",
                Headers = new Dictionary<string, string> { ["Access-Control-Allow-Origin"] = "*" },
                Body = body
            });
        });
        var page = await context.NewPageAsync();
        var domain = new DomainPartyClassifier(new PublicSuffixDomainResolver());
        var cookies = new CookiePartyClassifier(domain);
        var network = new NetworkPartyClassifier(domain);
        var baseline = new BeforeConsentObserver(cookies, network);
        if (state == ConsentState.BeforeConsent) baseline.Start(page);
        // Wait for an iframe request that is emitted last, rather than relying on page load to finish fetches.
        await page.RunAndWaitForRequestAsync(() => page.GotoAsync(MainUrl), request => request.Url == ThirdUrl);
        var consent = new ConsentScanResult
        {
            Observation = new ConsentObservation
            {
                DetectionStatus = ConsentDetectionStatus.Detected,
                RejectControlDetected = true, AcceptControlDetected = true
            },
            RejectSelector = "#reject", AcceptSelector = "#accept"
        };
        IReadOnlyCollection<NetworkRequestObservation> observations;
        if (state == ConsentState.BeforeConsent)
        {
            baseline.Stop(page);
            observations = baseline.GetNetworkObservations(page.Url);
            Assert.Contains(observations, value => value.ResourceType == "script" && value.PartyType == NetworkPartyType.FirstParty);
            Assert.Contains(observations, value => value.ResourceType == "document" && value.Domain == "frame.other.org"
                && value.PartyType == NetworkPartyType.ThirdParty);
        }
        else if (state == ConsentState.Rejected)
        {
            var result = await new RejectPageScanner(cookies, network).ScanAsync(page, consent);
            Assert.Equal(RejectScenarioStatus.Completed, result.Status);
            observations = result.NetworkRequests;
        }
        else
        {
            var result = await new AcceptPageScanner(cookies, network).ScanAsync(page, consent);
            Assert.Equal(AcceptScenarioStatus.Completed, result.Status);
            observations = result.NetworkRequests;
        }
        var first = observations.Where(value => value.RequestUrl == FirstUrl).ToArray();
        Assert.Equal(2, first.Length);
        Assert.All(first, value =>
        {
            Assert.Equal(NetworkPartyType.FirstParty, value.PartyType);
            Assert.Equal("api.example.co.uk", value.Domain);
            Assert.Equal("fetch", value.ResourceType);
        });
        Assert.Equal(NetworkPartyType.ThirdParty, Assert.Single(observations, value => value.RequestUrl == ThirdUrl).PartyType);
        Assert.All(observations, value =>
        {
            Assert.Equal(state, value.ConsentState);
            Assert.Equal(1, value.OccurrenceCount);
        });
    }

    [Theory]
    [InlineData("https://example.com/", NetworkPartyType.FirstParty)]
    [InlineData("https://other.org/after-redirect", NetworkPartyType.ThirdParty)]
    [InlineData(null, NetworkPartyType.Unknown)]
    public void Observer_ClassifiesAfterCapture_WhenFinalMainPageIsKnown(string? finalUrl, NetworkPartyType expected)
    {
        var observer = new NetworkRequestObserver(
            new NetworkPartyClassifier(new DomainPartyClassifier(new PublicSuffixDomainResolver())), ConsentState.Accepted);
        var request = new Mock<IRequest>(MockBehavior.Strict);
        request.SetupGet(value => value.Url).Returns("https://cdn.example.com/script.js");
        request.SetupGet(value => value.ResourceType).Returns("script");
        // No frame is provided: it must never be needed as the classification reference.
        observer.Observe(request.Object);

        var observation = Assert.Single(observer.GetObservations(finalUrl));

        Assert.Equal(expected, observation.PartyType);
        Assert.Equal("https://cdn.example.com/script.js", observation.RequestUrl);
        Assert.Equal(ConsentState.Accepted, observation.ConsentState);
    }

    [Fact]
    public async Task WebsiteScanner_UsesGuardedFinalUrlForAllThreeNetworkMeasurements()
    {
        await using var server = new PolicyTestServer();
        server.RedirectPages["/start"] = server.Origin + "/final";
        server.HtmlPages["/frame"] = "<html><body>Frame</body></html>";
        server.HtmlPages["/after"] = "Recorded";
        server.HtmlPages["/final"] = """
            <html><body><iframe src="/frame"></iframe>
            <div role="dialog">We use cookies.
                <button onclick="fetch('/after')">Accept all</button>
                <button onclick="fetch('/after')">Reject all</button>
            </div></body></html>
            """;
        var classifier = new Mock<INetworkPartyClassifier>(MockBehavior.Strict);
        classifier.Setup(value => value.Classify(It.IsAny<string>(), server.Origin + "/final"))
            .Returns(NetworkPartyType.ThirdParty);
        var scanner = new WebsiteScanner(new PrivacyPolicyLocator(), server.IsAllowedAsync,
            networkPartyClassifier: classifier.Object);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await scanner.ScanAsync(Guid.NewGuid(), server.Origin + "/start", timeout.Token);

        Assert.NotEmpty(result.NetworkRequestObservations);
        Assert.Contains(result.NetworkRequestObservations, value => value.RequestUrl == server.Origin + "/frame");
        Assert.Equal(RejectScenarioStatus.Completed, result.RejectResult!.Status);
        Assert.Equal(AcceptScenarioStatus.Completed, result.AcceptResult!.Status);
        Assert.Single(result.RejectResult.NetworkRequests);
        Assert.Single(result.AcceptResult.NetworkRequests);
        var all = result.NetworkRequestObservations.Concat(result.RejectResult.NetworkRequests)
            .Concat(result.AcceptResult.NetworkRequests).ToArray();
        Assert.All(all, value => Assert.Equal(NetworkPartyType.ThirdParty, value.PartyType));
        classifier.Verify(value => value.Classify(It.IsAny<string>(), server.Origin + "/final"), Times.Exactly(all.Length));
        classifier.VerifyNoOtherCalls();
    }
}
