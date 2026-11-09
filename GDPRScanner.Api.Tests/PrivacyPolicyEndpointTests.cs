using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GDPRScanner.Domain.Entities.Findings;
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
        Assert.Empty(body.GetProperty("findings").EnumerateArray());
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
        Assert.Empty(body.GetProperty("findings").EnumerateArray());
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

    // Verify stored findings through the real HTTP endpoint and JSON contract.
    [Theory]
    [InlineData(FindingType.Observed)]
    [InlineData(FindingType.PotentialIssue)]
    [InlineData(FindingType.ManualReviewRequired)]
    public async Task Get_Findings_ReturnsTypeAndSupportingEvidence(FindingType type)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, ScanStatus.Completed);
        var observation = new PrivacyPolicyObservation(PolicyDetectionStatus.Found, true,
            "https://example.com/privacy")
        {
            ScanId = id, SourcePageUrl = "https://example.com",
            MatchedLinkText = "Integritetspolicy"
        };
        var unknownObservationId = Guid.NewGuid();
        var finding = new Finding("TEST_RULE", type, "Review policy",
            "Review the observed information.", new[] { observation.Id, unknownObservationId });
        factory.Services.GetRequiredService<IPrivacyPolicyStore>().Save(new PrivacyPolicyResult
        { Observation = observation, Findings = new[] { finding } });

        using var response = await client.GetAsync($"/api/scans/{id}/privacy-policy");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var item = Assert.Single(body.GetProperty("findings").EnumerateArray());
        Assert.Equal(finding.Id, item.GetProperty("id").GetGuid());
        Assert.Equal(finding.RuleId, item.GetProperty("ruleId").GetString());
        Assert.Equal(type.ToString(), item.GetProperty("type").GetString());
        Assert.Equal(finding.Title, item.GetProperty("title").GetString());
        Assert.Equal(finding.Description, item.GetProperty("description").GetString());
        var evidence = item.GetProperty("evidence").EnumerateArray().ToArray();
        Assert.Equal(2, evidence.Length);
        var matched = Assert.Single(evidence, e => e.GetProperty("observationId").GetGuid() == observation.Id);
        Assert.Equal(observation.SourcePageUrl, matched.GetProperty("sourceUrl").GetString());
        Assert.Equal(observation.MatchedLinkText, matched.GetProperty("text").GetString());
        // Never attach another observation's evidence to an unresolved ID.
        var unresolved = Assert.Single(evidence, e => e.GetProperty("observationId").GetGuid() == unknownObservationId);
        Assert.Equal(JsonValueKind.Null, unresolved.GetProperty("sourceUrl").ValueKind);
        Assert.Equal(JsonValueKind.Null, unresolved.GetProperty("text").ValueKind);
        Assert.False(body.GetProperty("policy").TryGetProperty("findings", out _));

        var otherId = SeedScan(factory, ScanStatus.Completed);
        using var otherResponse = await client.GetAsync($"/api/scans/{otherId}/privacy-policy");
        var otherBody = await otherResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(otherBody.GetProperty("findings").EnumerateArray());
    }

    [Fact]
    public async Task Get_EvidenceWithoutText_ReturnsSourceAndNullText()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, ScanStatus.Completed);
        var observation = new PrivacyPolicyObservation(PolicyDetectionStatus.NotDetected, true)
        { ScanId = id, SourcePageUrl = "https://example.com" };
        var finding = new Finding("NO_POLICY", FindingType.PotentialIssue,
            "No policy detected", "Review the scanned page.", new[] { observation.Id });
        factory.Services.GetRequiredService<IPrivacyPolicyStore>().Save(new PrivacyPolicyResult
        { Observation = observation, Findings = new[] { finding } });

        using var response = await client.GetAsync($"/api/scans/{id}/privacy-policy");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var item = Assert.Single(body.GetProperty("findings").EnumerateArray());
        var evidence = Assert.Single(item.GetProperty("evidence").EnumerateArray());
        Assert.Equal(observation.Id, evidence.GetProperty("observationId").GetGuid());
        Assert.Equal(observation.SourcePageUrl, evidence.GetProperty("sourceUrl").GetString());
        Assert.Equal(JsonValueKind.Null, evidence.GetProperty("text").ValueKind);
    }
    [Fact]
    public async Task Get_TransferInformationAbsent_PreservesAssessmentStatus()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, ScanStatus.Completed);
        var observation = new PrivacyPolicyObservation(PolicyDetectionStatus.Found, true,
            "https://example.com/privacy", PolicyRetrievalStatus.Succeeded)
            { ScanId = id, SourcePageUrl = "https://example.com" };
        var content = new GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy
            { ObservationId = observation.Id, Text = "We process personal data to answer questions." };
        content.AnalysisObservations = new GDPRScanner.Application.Analysis.PrivacyPolicyAnalyzer().Analyze(content);
        factory.Services.GetRequiredService<IPrivacyPolicyStore>().Save(new PrivacyPolicyResult
            { Observation = observation, Content = content });

        using var response = await client.GetAsync($"/api/scans/{id}/privacy-policy");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var transfer = Assert.Single(body.GetProperty("policy").GetProperty("analysis").EnumerateArray(),
            item => item.GetProperty("category").GetString() == "InternationalTransfers");
        Assert.Equal("ManualReviewRequired", transfer.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, transfer.GetProperty("evidenceText").ValueKind);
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
