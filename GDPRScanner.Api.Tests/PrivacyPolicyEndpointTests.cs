using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GDPRScanner.Application.Abstractions;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Domain.Enums;
using GDPRScanner.Shared.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

public class PrivacyPolicyEndpointTests
{
    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    [Theory]
    [InlineData("invalid", HttpStatusCode.BadRequest)]
    [InlineData("11111111-1111-1111-1111-111111111111", HttpStatusCode.NotFound)]
    public async Task Get_InvalidOrUnknownId_ReturnsExpectedError(string id, HttpStatusCode expected)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        using var response = await client.GetAsync($"/api/scans/{id}/privacy-policy");
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(ScanStatus.Queued)]
    [InlineData(ScanStatus.Running)]
    [InlineData(ScanStatus.Failed)]
    public async Task Get_NoPolicyResult_ReturnsScanStatusAndNullPolicy(ScanStatus status)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, status);
        using var response = await client.GetAsync($"/api/scans/{id}/privacy-policy");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, body.GetProperty("scanId").GetGuid());
        Assert.Equal(status.ToString(), body.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("policy").ValueKind);
        if (status == ScanStatus.Failed)
            Assert.Equal("Scan failed.", body.GetProperty("errorMessage").GetString());
    }

    [Theory]
    [InlineData(PolicyDetectionStatus.Found, PolicyRetrievalStatus.Succeeded)]
    [InlineData(PolicyDetectionStatus.Found, PolicyRetrievalStatus.Failed)]
    [InlineData(PolicyDetectionStatus.NotDetected, PolicyRetrievalStatus.NotAttempted)]
    [InlineData(PolicyDetectionStatus.CouldNotCheck, PolicyRetrievalStatus.NotAttempted)]
    public async Task Get_StoredResult_ReturnsObservationAndAvailableMetadata(
        PolicyDetectionStatus detection, PolicyRetrievalStatus retrieval)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, ScanStatus.Completed);
        var observation = new PrivacyPolicyObservation(
            PolicyDetectionStatus.NotDetected, searchCompleted: true, 
            retrievalStatus: PolicyRetrievalStatus.NotAttempted)
        {
            ScanId = id, SourcePageUrl = "https://example.com",
            DetectionStatus = detection, RetrievalStatus = retrieval,
            PolicyUrl = detection == PolicyDetectionStatus.Found ? "https://example.com/privacy" : null,
            ErrorMessage = retrieval == PolicyRetrievalStatus.Failed ? "Policy retrieval failed." : null
        };
        var content = retrieval == PolicyRetrievalStatus.Succeeded ? new PrivacyPolicy
        {
            ObservationId = observation.Id, FinalUrl = "https://example.com/privacy-final",
            PageTitle = "Privacy policy", Text = "Internal policy text"
        } : null;
        factory.Services.GetRequiredService<IPrivacyPolicyStore>().Save(new PrivacyPolicyResult
        {
            Observation = observation, Content = content
        });

        using var response = await client.GetAsync($"/api/scans/{id}/privacy-policy");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("https://example.com", body.GetProperty("scannedUrl").GetString());
        var policy = body.GetProperty("policy");
        Assert.Equal(id, policy.GetProperty("scanId").GetGuid());
        Assert.Equal(detection.ToString(), policy.GetProperty("detectionStatus").GetString());
        Assert.Equal(retrieval.ToString(), policy.GetProperty("retrievalStatus").GetString());
        Assert.Equal(observation.PolicyUrl, policy.GetProperty("policyUrl").GetString());
        Assert.Equal(observation.ErrorMessage, policy.GetProperty("errorMessage").GetString());
        Assert.Equal(content?.FinalUrl, policy.GetProperty("finalUrl").GetString());
        Assert.Equal(content?.PageTitle, policy.GetProperty("pageTitle").GetString());
        Assert.False(policy.TryGetProperty("text", out _));
    }

    private static Guid SeedScan(WebApplicationFactory<Program> factory, ScanStatus status)
    {
        var id = Guid.NewGuid();
        // Seed the store directly; no browser or queued scan is needed.
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        {
            Id = id, Url = "https://example.com", Status = status,
            ErrorMessage = status == ScanStatus.Failed ? "Scan failed." : null
        });
        return id;
    }
}
