using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Scanning;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GDPRScanner.Shared.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

/// <summary>
/// Verifies Reject metadata, raw evidence, comparisons and missing/failed outcomes through HTTP.
/// Test data is stored directly, so these tests do not open browsers or contact external sites.
/// </summary>
public class RejectEndpointTests
{
    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static Guid SeedScan(WebApplicationFactory<Program> factory, ScanStatus status)
    {
        var id = Guid.NewGuid();
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        {
            Id = id, Url = "https://example.com", Status = status,
            ErrorMessage = status == ScanStatus.Failed ? "Scan failed." : null
        });
        return id;
    }

    [Theory]
    [InlineData("invalid", HttpStatusCode.BadRequest)]
    [InlineData("11111111-1111-1111-1111-111111111111", HttpStatusCode.NotFound)]
    public async Task Get_InvalidOrUnknownScan_ReturnsExpectedError(string id, HttpStatusCode status)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        using var response = await client.GetAsync($"/api/scans/{id}/reject");
        Assert.Equal(status, response.StatusCode);
    }

    [Theory]
    [InlineData(ScanStatus.Queued)]
    [InlineData(ScanStatus.Running)]
    [InlineData(ScanStatus.Completed)]
    [InlineData(ScanStatus.Failed)]
    public async Task Get_NoSavedResult_ReturnsNullRejectAndScanMetadata(ScanStatus status)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, status);
        using var response = await client.GetAsync($"/api/scans/{id}/reject");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, body.GetProperty("scanId").GetGuid());
        Assert.Equal("https://example.com", body.GetProperty("scannedUrl").GetString());
        Assert.Equal(status.ToString(), body.GetProperty("status").GetString());
        Assert.Equal(status == ScanStatus.Failed ? "Scan failed." : null, body.GetProperty("errorMessage").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("reject").ValueKind);
    }

    [Theory]
    [InlineData(RejectScenarioStatus.NotAttempted)]
    [InlineData(RejectScenarioStatus.ControlMissing)]
    [InlineData(RejectScenarioStatus.InteractionFailed)]
    [InlineData(RejectScenarioStatus.ObservationFailed)]
    public async Task Get_IncompleteReject_ReturnsOutcomeWithoutComparison(RejectScenarioStatus status)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, ScanStatus.Completed);
        await factory.Services.GetRequiredService<IRejectResultStore>().SaveAsync(new RejectAnalysisResult
        {
            ScanId = id,
            Scenario = new RejectScanResult { Status = status, ErrorMessage = "Reject could not be completed." }
        });
        using var response = await client.GetAsync($"/api/scans/{id}/reject");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Completed", body.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("errorMessage").ValueKind);
        var reject = body.GetProperty("reject");
        Assert.Equal(status.ToString(), reject.GetProperty("status").GetString());
        Assert.Equal("Reject could not be completed.", reject.GetProperty("errorMessage").GetString());
        Assert.Equal(JsonValueKind.Null, reject.GetProperty("comparison").ValueKind);
        Assert.Empty(reject.GetProperty("cookies").EnumerateArray());
        Assert.Empty(reject.GetProperty("networkRequests").EnumerateArray());
    }

    [Fact]
    public async Task Get_CompletedReject_ReturnsAllComparisonGroupsAndEvidence()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, ScanStatus.Completed);
        var beforeCookies = new[] { Cookie("shared", ConsentState.BeforeConsent), Cookie("removed", ConsentState.BeforeConsent) };
        var beforeRequests = new[] { Request("shared", ConsentState.BeforeConsent), Request("removed", ConsentState.BeforeConsent) };
        var scenario = new RejectScanResult
        {
            Status = RejectScenarioStatus.Completed,
            Cookies = new[] { Cookie("shared", ConsentState.Rejected), Cookie("added", ConsentState.Rejected) },
            NetworkRequests = new[] { Request("shared", ConsentState.Rejected), Request("added", ConsentState.Rejected) }
        };
        var comparison = new RejectComparisonService().Compare(beforeCookies, beforeRequests, scenario)!;
        await factory.Services.GetRequiredService<IRejectResultStore>().SaveAsync(new RejectAnalysisResult
        { ScanId = id, Scenario = scenario, Comparison = comparison });

        using var response = await client.GetAsync($"/api/scans/{id}/reject");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var reject = body.GetProperty("reject");
        Assert.Equal("Completed", reject.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, reject.GetProperty("errorMessage").ValueKind);
        Assert.Equal(2, reject.GetProperty("cookies").GetArrayLength());
        Assert.Equal(2, reject.GetProperty("networkRequests").GetArrayLength());
        var actual = reject.GetProperty("comparison");
        AssertCookie(Assert.Single(actual.GetProperty("addedCookies").EnumerateArray()), Assert.Single(comparison.AddedCookies));
        AssertCookie(Assert.Single(actual.GetProperty("removedCookies").EnumerateArray()), Assert.Single(comparison.RemovedCookies));
        AssertCookie(Assert.Single(actual.GetProperty("remainingCookies").EnumerateArray()), Assert.Single(comparison.RemainingCookies));
        AssertRequest(Assert.Single(actual.GetProperty("addedRequests").EnumerateArray()), Assert.Single(comparison.AddedRequests));
        AssertRequest(Assert.Single(actual.GetProperty("removedRequests").EnumerateArray()), Assert.Single(comparison.RemovedRequests));
        AssertRequest(Assert.Single(actual.GetProperty("remainingRequests").EnumerateArray()), Assert.Single(comparison.RemainingRequests));
        Assert.False(reject.TryGetProperty("rejectSelector", out _));

        // The result request must not leak evidence belonging to a different scan.
        var otherId = SeedScan(factory, ScanStatus.Completed);
        using var other = await client.GetAsync($"/api/scans/{otherId}/reject");
        var otherBody = await other.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, otherBody.GetProperty("reject").ValueKind);
    }

    [Fact]
    public async Task Get_CompletedEmptyMeasurement_HasAnEmptyComparisonInsteadOfNull()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, ScanStatus.Completed);
        await factory.Services.GetRequiredService<IRejectResultStore>().SaveAsync(new RejectAnalysisResult
        {
            ScanId = id,
            Scenario = new RejectScanResult { Status = RejectScenarioStatus.Completed },
            Comparison = new RejectComparisonResult()
        });
        using var response = await client.GetAsync($"/api/scans/{id}/reject");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var comparison = body.GetProperty("reject").GetProperty("comparison");
        Assert.Equal(JsonValueKind.Object, comparison.ValueKind);
        foreach (var group in comparison.EnumerateObject()) Assert.Empty(group.Value.EnumerateArray());
    }


    [Theory]
    [InlineData(RejectionMethod.DirectControl, RejectScenarioStatus.Completed)]
    [InlineData(RejectionMethod.SettingsFlow, RejectScenarioStatus.Completed)]
    [InlineData(RejectionMethod.SettingsFlow, RejectScenarioStatus.ObservationFailed)]
    [InlineData(RejectionMethod.None, RejectScenarioStatus.SettingsUnsupported)]
    public async Task Get_PreservesRejectionMethodAndOutcome(RejectionMethod method, RejectScenarioStatus status)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, ScanStatus.Completed);
        await factory.Services.GetRequiredService<IRejectResultStore>().SaveAsync(new RejectAnalysisResult
        {
            ScanId = id,
            Scenario = new RejectScanResult { Status = status, RejectionMethod = method },
            Comparison = status == RejectScenarioStatus.Completed ? new RejectComparisonResult() : null
        });
        using var response = await client.GetAsync($"/api/scans/{id}/reject");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var reject = body.GetProperty("reject");
        Assert.Equal(method.ToString(), reject.GetProperty("rejectionMethod").GetString());
        Assert.Equal(status.ToString(), reject.GetProperty("status").GetString());
        Assert.Equal(status == RejectScenarioStatus.Completed ? JsonValueKind.Object : JsonValueKind.Null,
            reject.GetProperty("comparison").ValueKind);
    }

    private static CookieObservation Cookie(string name, ConsentState state) =>
        new(name, "example.com", "/", true, true, "Lax", new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc), state);
    private static NetworkRequestObservation Request(string name, ConsentState state) =>
        new("https://example.com/" + name, "example.com", "fetch", state);

    private static void AssertCookie(JsonElement actual, CookieObservation expected)
    {
        Assert.Equal(expected.Id, actual.GetProperty("id").GetGuid());
        Assert.Equal(expected.Name, actual.GetProperty("name").GetString());
        Assert.Equal(expected.Domain, actual.GetProperty("domain").GetString());
        Assert.Equal(expected.Path, actual.GetProperty("path").GetString());
        Assert.Equal(expected.Secure, actual.GetProperty("secure").GetBoolean());
        Assert.Equal(expected.HttpOnly, actual.GetProperty("httpOnly").GetBoolean());
        Assert.Equal(expected.SameSite, actual.GetProperty("sameSite").GetString());
        Assert.Equal(expected.ExpiresAtUtc, actual.GetProperty("expiresAtUtc").GetDateTime());
        Assert.Equal(expected.ConsentState.ToString(), actual.GetProperty("consentState").GetString());
    }

    private static void AssertRequest(JsonElement actual, NetworkRequestObservation expected)
    {
        Assert.Equal(expected.Id, actual.GetProperty("id").GetGuid());
        Assert.Equal(expected.RequestUrl, actual.GetProperty("requestUrl").GetString());
        Assert.Equal(expected.Domain, actual.GetProperty("domain").GetString());
        Assert.Equal(expected.ResourceType, actual.GetProperty("resourceType").GetString());
        Assert.Equal(expected.ConsentState.ToString(), actual.GetProperty("consentState").GetString());
    }
}
