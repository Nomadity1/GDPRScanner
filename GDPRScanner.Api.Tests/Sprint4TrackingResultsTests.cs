using System.Net.Http.Json;
using System.Text.Json;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Domain.Enums.Network;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace GDPRScanner.Api.Tests;

public sealed class Sprint4TrackingResultsTests
{
    [Fact]
    public async Task CompletedScan_ExposesTrackingResultsAcrossAllConsentScenarios()
    {
        const string url = "https://example.com/";
        const string bannerText = "By continuing to use this website, you agree to cookies.";
        var expiry = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        CookieObservation Cookie(ConsentState state) =>
            new("wp_consent_statistics", "example.com", "/", false, true, "Lax", expiry, state, CookiePartyType.FirstParty);
        NetworkRequestObservation Request(ConsentState state) =>
            new("https://player.vimeo.com/video", "player.vimeo.com", "iframe", state, NetworkPartyType.ThirdParty, 2);

        const string unknownCookie = "gdpr_scanner_fixture_unregistered_37";
        const string analyticsUrl = "https://www.google-analytics.com/g/collect";
        CookieObservation RejectedCookie(string name) =>
            new(name, "example.com", "/", false, false, "Lax", null, ConsentState.Rejected, CookiePartyType.FirstParty);

        var scanner = new Mock<IWebsiteScanner>(MockBehavior.Strict);
        scanner.Setup(service => service.ScanAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, string source, CancellationToken _) => new WebsiteScanResult
            {
                ScanId = id,
                SourcePageUrl = source,
                PrivacyPolicyObservation = new PrivacyPolicyObservation(PolicyDetectionStatus.NotDetected, true)
                {
                    ScanId = id,
                    SourcePageUrl = source
                },
                CookieInformationObservation = CookieInformationObservation.Found(source, url + "cookies", "Cookie Policy"),
                ConsentObservation = new ConsentObservation
                {
                    ScanId = id,
                    SourcePageUrl = source,
                    DetectionStatus = ConsentDetectionStatus.Detected,
                    AcceptControlDetected = true,
                    RejectControlDetected = true,
                    SettingsControlDetected = true,
                    PassiveConsentWordingText = bannerText
                },
                CookieObservations = [Cookie(ConsentState.BeforeConsent)],
                NetworkRequestObservations = [Request(ConsentState.BeforeConsent)],
                RejectResult = new RejectScanResult
                {
                    Status = RejectScenarioStatus.Completed,
                    Cookies = [Cookie(ConsentState.Rejected), RejectedCookie("_ga"), RejectedCookie(unknownCookie)],
                    NetworkRequests =
                    [
                        Request(ConsentState.Rejected),
                        new(analyticsUrl, "www.google-analytics.com", "fetch", ConsentState.Rejected, NetworkPartyType.ThirdParty)
                    ]
                },
                AcceptResult = new AcceptScanResult
                {
                    Status = AcceptScenarioStatus.Completed,
                    Cookies = [Cookie(ConsentState.Accepted)],
                    NetworkRequests = [Request(ConsentState.Accepted)]
                }
            });

        // Use the real worker, stores and HTTP endpoints with deterministic browser observations.
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IWebsiteScanner>();
                services.AddSingleton(scanner.Object);
            }));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var start = await client.PostAsJsonAsync("/api/scans", new { Url = url }, timeout.Token);
        start.EnsureSuccessStatusCode();
        var started = await start.Content.ReadFromJsonAsync<JsonElement>(timeout.Token);
        var scanId = started.GetProperty("scanId").GetGuid();

        Task<JsonElement> Read(string route) =>
            client.GetFromJsonAsync<JsonElement>($"/api/scans/{scanId}/{route}", timeout.Token);

        JsonElement scan;
        do
        {
            scan = await Read("status");
            if (scan.GetProperty("status").GetString() is not ("Queued" or "Running"))
                break;
            await Task.Delay(25, timeout.Token);
        } while (true);
        Assert.Equal("Completed", scan.GetProperty("status").GetString());

        var cookies = await Read("cookies");
        var network = await Read("network");
        var reject = await Read("reject");
        var accept = await Read("accept");
        var thirdParties = await Read("third-parties");
        foreach (var result in new[] { cookies, network, reject, accept, thirdParties })
            Assert.Equal(scanId, result.GetProperty("scanId").GetGuid());

        var baselineCookie = Single(cookies, "observations");
        var baselineRequest = Single(network, "observations");
        AssertTrackingPair(baselineCookie, baselineRequest, "BeforeConsent", expiry);
        var rejected = reject.GetProperty("reject");
        AssertScenario(rejected, "Rejected", expiry);
        AssertScenario(accept.GetProperty("accept"), "Accepted", expiry);

        var rejectedCookies = rejected.GetProperty("cookies").EnumerateArray()
            .ToDictionary(cookie => cookie.GetProperty("name").GetString()!);
        Assert.Equal(3, rejectedCookies.Count);
        Assert.Equal("possibleIssue", rejectedCookies["_ga"].GetProperty("assessment").GetProperty("kind").GetString());
        Assert.Equal("manualReview", rejectedCookies[unknownCookie].GetProperty("assessment").GetProperty("kind").GetString());
        var analyticsRequest = Assert.Single(rejected.GetProperty("networkRequests").EnumerateArray(),
            request => request.GetProperty("requestUrl").GetString() == analyticsUrl);
        Assert.Equal("analytics", analyticsRequest.GetProperty("assessment").GetProperty("kind").GetString());

        Assert.Equal(2, thirdParties.GetProperty("thirdPartyDomainCount").GetInt32());
        Assert.Equal(2, thirdParties.GetProperty("knownServiceCount").GetInt32());
        var rows = thirdParties.GetProperty("observations").EnumerateArray().ToArray();
        Assert.Equal(4, rows.Length);
        var analyticsRow = Assert.Single(rows, row => row.GetProperty("domain").GetString() == "www.google-analytics.com");
        Assert.Equal("Rejected", analyticsRow.GetProperty("consentState").GetString());
        foreach (var state in new[] { "BeforeConsent", "Rejected", "Accepted" })
        {
            var row = Assert.Single(rows, item => item.GetProperty("consentState").GetString() == state
                && item.GetProperty("domain").GetString() == "player.vimeo.com");
            Assert.Equal("player.vimeo.com", row.GetProperty("domain").GetString());
            Assert.Equal("Vimeo", row.GetProperty("serviceName").GetString());
            Assert.Equal(2, row.GetProperty("requestCount").GetInt32());
        }

        var consent = (await Read("consent")).GetProperty("consent");
        Assert.True(consent.GetProperty("settingsControlDetected").GetBoolean());
        Assert.True(consent.GetProperty("passiveConsentWordingDetected").GetBoolean());
        Assert.Equal(bannerText, consent.GetProperty("passiveConsentWordingText").GetString());

        var findings = await Read("consent-findings");
        var bannerFinding = Assert.Single(findings.EnumerateArray(),
            finding => finding.GetProperty("ruleId").GetString() == "CONSENT-BANNER-001");
        Assert.Equal("ManualReviewRequired", bannerFinding.GetProperty("type").GetString());
        Assert.Equal("The banner appears to treat continued use as consent", bannerFinding.GetProperty("title").GetString());
        var bannerEvidence = Single(bannerFinding, "evidence");
        Assert.Equal(consent.GetProperty("id").GetGuid(), bannerEvidence.GetProperty("observationId").GetGuid());
        Assert.Equal("ConsentBanner", bannerEvidence.GetProperty("kind").GetString());
        Assert.Equal(bannerText, bannerEvidence.GetProperty("matchedText").GetString());
        Assert.Equal(url, bannerEvidence.GetProperty("sourcePageUrl").GetString());
        var trackingFinding = Assert.Single(findings.EnumerateArray(),
            finding => finding.GetProperty("ruleId").GetString() == "CONSENT-REQUEST-004");
        Assert.Equal(baselineRequest.GetProperty("id").GetGuid(),
            Single(trackingFinding, "evidence").GetProperty("observationId").GetGuid());

        var information = await Read("cookie-information");
        Assert.Equal(url + "cookies", information.GetProperty("cookieInformation").GetProperty("informationUrl").GetString());
        scanner.Verify(service => service.ScanAsync(scanId, It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static void AssertScenario(JsonElement scenario, string state, DateTime expiry)
    {
        Assert.Equal("Completed", scenario.GetProperty("status").GetString());
        var cookie = Assert.Single(scenario.GetProperty("cookies").EnumerateArray(),
            observation => observation.GetProperty("name").GetString() == "wp_consent_statistics");
        var request = Assert.Single(scenario.GetProperty("networkRequests").EnumerateArray(),
            observation => observation.GetProperty("domain").GetString() == "player.vimeo.com");
        AssertTrackingPair(cookie, request, state, expiry);

        var comparison = scenario.GetProperty("comparison");
        Assert.Equal(cookie.GetProperty("id").GetGuid(), Single(comparison, "remainingCookies").GetProperty("id").GetGuid());
        Assert.Equal(request.GetProperty("id").GetGuid(), Single(comparison, "remainingRequests").GetProperty("id").GetGuid());
    }

    private static void AssertTrackingPair(JsonElement cookie, JsonElement request, string state, DateTime expiry)
    {
        Assert.Equal("wp_consent_statistics", cookie.GetProperty("name").GetString());
        Assert.Equal("example.com", cookie.GetProperty("domain").GetString());
        Assert.Equal("/", cookie.GetProperty("path").GetString());
        Assert.False(cookie.GetProperty("secure").GetBoolean());
        Assert.True(cookie.GetProperty("httpOnly").GetBoolean());
        Assert.Equal("Lax", cookie.GetProperty("sameSite").GetString());
        Assert.Equal(expiry, cookie.GetProperty("expiresAtUtc").GetDateTime());
        Assert.Equal("FirstParty", cookie.GetProperty("partyType").GetString());
        Assert.Equal(state, cookie.GetProperty("consentState").GetString());
        var expectedAssessment = state == "BeforeConsent" ? "manualReview" : "savesChoice";
        var assessment = cookie.GetProperty("assessment");
        Assert.Equal(expectedAssessment, assessment.GetProperty("kind").GetString());
        Assert.Equal("statistics", assessment.GetProperty("consentCategory").GetString());
        Assert.Equal(state == "BeforeConsent" ? "wordpressBeforeChoice" : "wordpressChoice",
            assessment.GetProperty("reasonCode").GetString());

        Assert.Equal("https://player.vimeo.com/video", request.GetProperty("requestUrl").GetString());
        Assert.Equal("player.vimeo.com", request.GetProperty("domain").GetString());
        Assert.Equal("iframe", request.GetProperty("resourceType").GetString());
        Assert.Equal("ThirdParty", request.GetProperty("partyType").GetString());
        Assert.Equal(2, request.GetProperty("occurrenceCount").GetInt32());
        Assert.Equal(state, request.GetProperty("consentState").GetString());
    }

    private static JsonElement Single(JsonElement response, string property) =>
        Assert.Single(response.GetProperty(property).EnumerateArray());
}
