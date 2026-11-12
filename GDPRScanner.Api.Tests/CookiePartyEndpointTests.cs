using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;
using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Shared.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

public class CookiePartyEndpointTests
{
    [Fact]
    public void Dto_WithoutClassification_DefaultsToUnknown()
    {
        Assert.Equal("Unknown", new CookieObservationDto().PartyType);
    }

    [Theory]
    [InlineData("cookies", CookiePartyType.FirstParty)]
    [InlineData("cookies", CookiePartyType.ThirdParty)]
    [InlineData("cookies", CookiePartyType.Unknown)]
    [InlineData("reject", CookiePartyType.FirstParty)]
    [InlineData("reject", CookiePartyType.ThirdParty)]
    [InlineData("reject", CookiePartyType.Unknown)]
    [InlineData("accept", CookiePartyType.FirstParty)]
    [InlineData("accept", CookiePartyType.ThirdParty)]
    [InlineData("accept", CookiePartyType.Unknown)]
    public async Task Get_ReturnsSavedPartyType_WithoutChangingCookieAttributes(
        string endpoint, CookiePartyType partyType)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var id = Guid.NewGuid();
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        {
            Id = id, Url = "https://example.com", Status = ScanStatus.Completed, BeforeChoiceCookieSnapshotCount = 3
        });
        var state = endpoint == "reject" ? ConsentState.Rejected
            : endpoint == "accept" ? ConsentState.Accepted : ConsentState.BeforeConsent;
        var expires = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var cookie = new CookieObservation("observed", ".example.com", "/account",
            true, true, "Lax", expires, state, partyType);

        // Seed saved evidence only: this verifies HTTP mapping without running a scan or browser.
        if (endpoint == "cookies")
            await factory.Services.GetRequiredService<ICookieObservationStore>().SaveAsync(id, [cookie]);
        else if (endpoint == "reject")
            await factory.Services.GetRequiredService<IRejectResultStore>().SaveAsync(new RejectAnalysisResult
            {
                ScanId = id,
                Scenario = new RejectScanResult { Status = RejectScenarioStatus.Completed, Cookies = [cookie] },
                Comparison = new RejectComparisonResult { AddedCookies = [cookie] }
            });
        else
            await factory.Services.GetRequiredService<IAcceptResultStore>().SaveAsync(new AcceptAnalysisResult
            {
                ScanId = id,
                Scenario = new AcceptScanResult { Status = AcceptScenarioStatus.Completed, Cookies = [cookie] },
                Comparison = new AcceptComparisonResult { AddedCookies = [cookie] }
            });

        using var response = await client.GetAsync($"/api/scans/{id}/{endpoint}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, body.GetProperty("scanId").GetGuid());

        void AssertCookie(JsonElement actual)
        {
            // Check the serialized string, not just deserialization into a DTO with a default value.
            Assert.Equal(partyType.ToString(), actual.GetProperty("partyType").GetString());
            Assert.Equal(state.ToString(), actual.GetProperty("consentState").GetString());
            Assert.Equal(cookie.Id, actual.GetProperty("id").GetGuid());
            Assert.Equal(cookie.Name, actual.GetProperty("name").GetString());
            Assert.Equal(cookie.Domain, actual.GetProperty("domain").GetString());
            Assert.Equal(cookie.Path, actual.GetProperty("path").GetString());
            Assert.True(actual.GetProperty("secure").GetBoolean());
            Assert.True(actual.GetProperty("httpOnly").GetBoolean());
            Assert.Equal("Lax", actual.GetProperty("sameSite").GetString());
            Assert.Equal(expires, actual.GetProperty("expiresAtUtc").GetDateTime());
        }

        if (endpoint == "cookies")
        {
            Assert.Equal(3, body.GetProperty("beforeChoiceCookieSnapshotCount").GetInt32());
            AssertCookie(Assert.Single(body.GetProperty("observations").EnumerateArray()));
        }
        else
        {
            var scenario = body.GetProperty(endpoint);
            AssertCookie(Assert.Single(scenario.GetProperty("cookies").EnumerateArray()));
            AssertCookie(Assert.Single(scenario.GetProperty("comparison").GetProperty("addedCookies").EnumerateArray()));
        }
    }
}
