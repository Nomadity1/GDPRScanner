using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Models.Consent;

using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Network;

using GDPRScanner.Shared.DTOs.Network;
using GDPRScanner.Shared.Enums;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

public class NetworkMetadataEndpointTests
{
    [Fact]
    public void Dto_WithoutMetadata_DefaultsToUnknownAndOneOccurrence()
    {
        var dto = new NetworkRequestObservationDto();
        Assert.Equal("Unknown", dto.PartyType);
        Assert.Equal(1, dto.OccurrenceCount);
    }

    [Theory]
    [InlineData("network", NetworkPartyType.FirstParty)]
    [InlineData("network", NetworkPartyType.ThirdParty)]
    [InlineData("network", NetworkPartyType.Unknown)]
    [InlineData("reject", NetworkPartyType.FirstParty)]
    [InlineData("reject", NetworkPartyType.ThirdParty)]
    [InlineData("reject", NetworkPartyType.Unknown)]
    [InlineData("accept", NetworkPartyType.FirstParty)]
    [InlineData("accept", NetworkPartyType.ThirdParty)]
    [InlineData("accept", NetworkPartyType.Unknown)]
    public async Task Get_PreservesNetworkMetadata_InRawResultsAndAllComparisonGroups(
        string endpoint, NetworkPartyType partyType)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var id = Guid.NewGuid();
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        {
            Id = id, Url = "https://example.com", Status = ScanStatus.Completed
        });
        var state = endpoint == "reject" ? ConsentState.Rejected
            : endpoint == "accept" ? ConsentState.Accepted : ConsentState.BeforeConsent;
        NetworkRequestObservation Request(string name, ConsentState consent, int count) =>
            new($"https://cdn.example.com/{name}?version=2", "cdn.example.com", "fetch", consent, partyType, count);
        var added = new NetworkRequestObservation("https://region1.google-analytics.com/g/collect?private=example",
            "region1.google-analytics.com", "fetch", state, partyType, 5);
        var remaining = Request("shared", state, 7);
        var removed = Request("removed", ConsentState.BeforeConsent, 3);

        // Seed stored evidence directly: this tests the HTTP contract without opening a browser.
        if (endpoint == "network")
            await factory.Services.GetRequiredService<INetworkObservationStore>().SaveAsync(id, [added, remaining]);
        else if (endpoint == "reject")
            await factory.Services.GetRequiredService<IRejectResultStore>().SaveAsync(new RejectAnalysisResult
            {
                ScanId = id,
                Scenario = new RejectScanResult
                {
                    Status = RejectScenarioStatus.Completed, NetworkRequests = [added, remaining]
                },
                Comparison = new RejectComparisonResult
                {
                    AddedRequests = [added], RemainingRequests = [remaining], RemovedRequests = [removed]
                }
            });
        else
            await factory.Services.GetRequiredService<IAcceptResultStore>().SaveAsync(new AcceptAnalysisResult
            {
                ScanId = id,
                Scenario = new AcceptScanResult
                {
                    Status = AcceptScenarioStatus.Completed, NetworkRequests = [added, remaining]
                },
                Comparison = new AcceptComparisonResult
                {
                    AddedRequests = [added], RemainingRequests = [remaining], RemovedRequests = [removed]
                }
            });

        using var response = await client.GetAsync($"/api/scans/{id}/{endpoint}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, body.GetProperty("scanId").GetGuid());

        void AssertRequest(NetworkRequestObservation expected, JsonElement actual)
        {
            // Verify JSON properties explicitly so a DTO default cannot hide a missing mapping.
            Assert.Equal(expected.PartyType.ToString(), actual.GetProperty("partyType").GetString());
            Assert.Equal(expected.OccurrenceCount, actual.GetProperty("occurrenceCount").GetInt32());
            Assert.Equal(expected.Id, actual.GetProperty("id").GetGuid());
            Assert.Equal(expected.RequestUrl, actual.GetProperty("requestUrl").GetString());
            Assert.Equal(expected.Domain, actual.GetProperty("domain").GetString());
            Assert.Equal(expected.ResourceType, actual.GetProperty("resourceType").GetString());
            Assert.Equal(expected.ConsentState.ToString(), actual.GetProperty("consentState").GetString());
        }

        var observations = endpoint == "network" ? body.GetProperty("observations")
            : body.GetProperty(endpoint).GetProperty("networkRequests");
        var raw = observations.EnumerateArray().ToArray();
        Assert.Equal(2, raw.Length);
        AssertRequest(added, Assert.Single(raw, value => value.GetProperty("id").GetGuid() == added.Id));
        AssertRequest(remaining, Assert.Single(raw, value => value.GetProperty("id").GetGuid() == remaining.Id));
        Assert.Equal(12, raw.Sum(value => value.GetProperty("occurrenceCount").GetInt32()));
        var assessment = Assert.Single(raw, value => value.GetProperty("id").GetGuid() == added.Id)
            .GetProperty("assessment");
        Assert.Equal("analytics", assessment.GetProperty("kind").GetString());
        Assert.Equal("googleAnalyticsCollection", assessment.GetProperty("reasonCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(assessment.GetProperty("reason").GetString()));
        Assert.True(assessment.GetProperty("reviewFirst").GetBoolean());
        Assert.Equal("/g/collect", assessment.GetProperty("path").GetString());
        if (endpoint != "network")
        {
            var comparison = body.GetProperty(endpoint).GetProperty("comparison");
            var compared = Assert.Single(comparison.GetProperty("addedRequests").EnumerateArray());
            AssertRequest(added, compared);
            Assert.Equal("googleAnalyticsCollection", compared.GetProperty("assessment").GetProperty("reasonCode").GetString());
            AssertRequest(remaining, Assert.Single(comparison.GetProperty("remainingRequests").EnumerateArray()));
            AssertRequest(removed, Assert.Single(comparison.GetProperty("removedRequests").EnumerateArray()));
        }
    }
}
