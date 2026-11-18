using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Abstractions.ThirdParties;

using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Entities.ThirdParties;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.PrivacyPolicies;

using GDPRScanner.Shared.Enums;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Moq;

namespace GDPRScanner.Api.Tests;

public class ThirdPartyEndpointTests
{
    [Fact]
    public async Task Get_PreservesSavedEvidenceAndCounts_WithoutStartingAnotherScan()
    {
        var scanner = new Mock<IWebsiteScanner>(MockBehavior.Strict);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IWebsiteScanner>();
                services.AddSingleton(scanner.Object);
            }));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var id = Guid.NewGuid();
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        { Id = id, Url = "https://example.com/", Status = ScanStatus.Completed });
        var analytics = new KnownService("Google Analytics", "Analytics", ["google-analytics.com"]);
        var youtube = new KnownService("YouTube", "Video", ["youtube.com", "youtube-nocookie.com"]);
        ThirdPartyDomainObservation[] saved = [
            new("www.google-analytics.com", ConsentState.BeforeConsent, 2, 10, analytics),
            new("www.google-analytics.com", ConsentState.Rejected, 1, 0, analytics),
            new("www.google-analytics.com", ConsentState.Accepted, 1, 7, analytics),
            new("www.youtube.com", ConsentState.Accepted, 1, 3, youtube),
            new("www.youtube-nocookie.com", ConsentState.Accepted, 1, 1, youtube),
            new("unknown-vendor.example", ConsentState.BeforeConsent, 1, 0)];
        await factory.Services.GetRequiredService<IThirdPartyDomainStore>().SaveAsync(id, saved);

        var policyUrl = "https://example.com/privacy";
        var policyObservation = new PrivacyPolicyObservation(PolicyDetectionStatus.Found, true)
        {
            ScanId = id,
            PolicyUrl = policyUrl,
            RetrievalStatus = PolicyRetrievalStatus.Succeeded
        };
        factory.Services.GetRequiredService<IPrivacyPolicyStore>().Save(new PrivacyPolicyResult
        {
            Observation = policyObservation,
            Content = new PrivacyPolicy
            {
                ObservationId = policyObservation.Id,
                FinalUrl = policyUrl,
                Text = "Vi delar uppgifter med analysleverantörer. Vi har inbäddade videor från YouTube."
            }
        });

        // Repeated reads use the same saved evidence and do not regenerate observation IDs.
        for (var read = 0; read < 2; read++)
        {
            using var response = await client.GetAsync($"/api/scans/{id}/third-parties");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(id, body.GetProperty("scanId").GetGuid());
            Assert.Equal("https://example.com/", body.GetProperty("scannedUrl").GetString());
            Assert.Equal("Completed", body.GetProperty("status").GetString());
            Assert.Equal(4, body.GetProperty("thirdPartyDomainCount").GetInt32());
            Assert.Equal(2, body.GetProperty("knownServiceCount").GetInt32());
            var references = body.GetProperty("policyReferences").EnumerateArray().ToArray();
            Assert.Equal(2, references.Length);
            var analyticsReference = Assert.Single(references, item => item.GetProperty("serviceName").GetString() == "Google Analytics");
            Assert.Equal("CategoryMentioned", analyticsReference.GetProperty("status").GetString());
            Assert.Contains("analysleverantörer", analyticsReference.GetProperty("excerpt").GetString());
            Assert.Equal(policyUrl, analyticsReference.GetProperty("sourceUrl").GetString());
            var youtubeReference = Assert.Single(references, item => item.GetProperty("serviceName").GetString() == "YouTube");
            Assert.Equal("ServiceMentioned", youtubeReference.GetProperty("status").GetString());
            var rows = body.GetProperty("observations").EnumerateArray().ToArray();
            Assert.Equal(6, rows.Length);
            foreach (var expected in saved)
            {
                var row = Assert.Single(rows, item => item.GetProperty("id").GetGuid() == expected.Id);
                Assert.Equal(expected.Domain, row.GetProperty("domain").GetString());
                Assert.Equal(expected.ConsentState.ToString(), row.GetProperty("consentState").GetString());
                Assert.Equal(expected.ObservationCount, row.GetProperty("observationCount").GetInt32());
                Assert.Equal(expected.RequestCount, row.GetProperty("requestCount").GetInt32());
                Assert.Equal(expected.ServiceName, row.GetProperty("serviceName").GetString());
                Assert.Equal(expected.ServiceCategory, row.GetProperty("serviceCategory").GetString());
                if (expected.KnownService is null)
                {
                    Assert.Equal(JsonValueKind.Null, row.GetProperty("serviceName").ValueKind);
                    Assert.Equal(JsonValueKind.Null, row.GetProperty("serviceCategory").ValueKind);
                }
                Assert.False(row.TryGetProperty("knownService", out _));
            }
        }
        scanner.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_UnknownScan_ReturnsNotFound_EvenIfAnOrphanSummaryExists()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var id = Guid.NewGuid();
        await factory.Services.GetRequiredService<IThirdPartyDomainStore>().SaveAsync(id, []);
        using var response = await client.GetAsync($"/api/scans/{id}/third-parties");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(ScanStatus.Queued)]
    [InlineData(ScanStatus.Running)]
    [InlineData(ScanStatus.Completed)]
    [InlineData(ScanStatus.Failed)]
    [InlineData(ScanStatus.Cancelled)]
    public async Task Get_WithoutSavedSummary_ReturnsNullRatherThanInventingAnEmptyResult(ScanStatus status)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var id = Guid.NewGuid();
        var error = status == ScanStatus.Failed ? "The scan failed." : null;
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        { Id = id, Url = "https://example.com/", Status = status, ErrorMessage = error });

        using var response = await client.GetAsync($"/api/scans/{id}/third-parties");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(status.ToString(), body.GetProperty("status").GetString());
        Assert.Equal(error, body.GetProperty("errorMessage").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("observations").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("thirdPartyDomainCount").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("knownServiceCount").ValueKind);
    }

    [Fact]
    public async Task Get_SavedEmptySummary_ReturnsZeroCountsAndAnEmptyArray()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var id = Guid.NewGuid();
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        { Id = id, Url = "https://example.com/", Status = ScanStatus.Completed });
        await factory.Services.GetRequiredService<IThirdPartyDomainStore>().SaveAsync(id, []);

        var body = await client.GetFromJsonAsync<JsonElement>($"/api/scans/{id}/third-parties");
        Assert.Equal(0, body.GetProperty("thirdPartyDomainCount").GetInt32());
        Assert.Equal(0, body.GetProperty("knownServiceCount").GetInt32());
        Assert.Empty(body.GetProperty("observations").EnumerateArray());
    }

    [Fact]
    public async Task Get_DifferentScans_KeepTheirSavedSummariesSeparate()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var store = factory.Services.GetRequiredService<IThirdPartyDomainStore>();
        foreach (var domain in new[] { "first.example", "second.example" })
        {
            var id = Guid.NewGuid();
            factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
            { Id = id, Url = "https://example.com/", Status = ScanStatus.Completed });
            await store.SaveAsync(id, [new ThirdPartyDomainObservation(domain, ConsentState.BeforeConsent, 1, 0)]);
            var body = await client.GetFromJsonAsync<JsonElement>($"/api/scans/{id}/third-parties");
            Assert.Equal(domain, Assert.Single(body.GetProperty("observations").EnumerateArray()).GetProperty("domain").GetString());
        }
    }
}
