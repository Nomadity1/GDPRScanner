using System.Net.Http.Json;
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Shared.Responses.Consent;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

public sealed class ConsentFindingEvidenceEndpointTests
{
    [Fact]
    public async Task Get_ResolvesEvidenceAcrossConsentScenariosAndKeepsMissingIds()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var services = factory.Services;
        var scanId = Guid.NewGuid();
        var cookie = new CookieObservation("session", "example.com", "/", false, true, null, null,
            ConsentState.BeforeConsent);
        var beforeRequest = new NetworkRequestObservation("https://cdn.example.net/before.js",
            "cdn.example.net", "script", ConsentState.BeforeConsent);
        var rejectRequest = new NetworkRequestObservation("https://cdn.example.net/a.js",
            "cdn.example.net", "script", ConsentState.Rejected);
        var acceptRequest = new NetworkRequestObservation("https://cdn.example.net/b.js",
            "cdn.example.net", "script", ConsentState.Accepted);
        var missingId = Guid.NewGuid();
        Guid[] ids = [cookie.Id, beforeRequest.Id, rejectRequest.Id, acceptRequest.Id, missingId];

        await services.GetRequiredService<ICookieObservationStore>().SaveAsync(scanId, [cookie]);
        await services.GetRequiredService<INetworkObservationStore>().SaveAsync(scanId, [beforeRequest]);
        await services.GetRequiredService<IRejectResultStore>().SaveAsync(new RejectAnalysisResult
        {
            ScanId = scanId,
            Comparison = new RejectComparisonResult(),
            Scenario = new RejectScanResult
            {
                Status = RejectScenarioStatus.Completed,
                NetworkRequests = [rejectRequest]
            }
        });
        await services.GetRequiredService<IAcceptResultStore>().SaveAsync(new AcceptAnalysisResult
        {
            ScanId = scanId,
            Comparison = new AcceptComparisonResult(),
            Scenario = new AcceptScanResult
            {
                Status = AcceptScenarioStatus.Completed,
                NetworkRequests = [acceptRequest]
            }
        });
        await services.GetRequiredService<IFindingStore>().SaveAsync(scanId,
            [new Finding("CONSENT-TEST", FindingType.Observed, "Finding", "Description", ids)]);

        var findings = await client.GetFromJsonAsync<ConsentFindingResponse[]>(
            $"/api/scans/{scanId}/consent-findings");

        var finding = Assert.Single(findings!);
        Assert.Equal<Guid>(ids, finding.SupportingObservationIds);
        Assert.Collection(finding.Evidence,
            evidence =>
            {
                Assert.Equal(cookie.Id, evidence.ObservationId);
                Assert.Equal("Cookie", evidence.Kind);
                Assert.Equal(cookie.Name, evidence.CookieName);
                Assert.Equal(cookie.Domain, evidence.Domain);
                Assert.Equal(cookie.Secure, evidence.Secure);
                Assert.Equal("BeforeConsent", evidence.ConsentState);
            },
            evidence =>
            {
                Assert.Equal(beforeRequest.Id, evidence.ObservationId);
                Assert.Equal(beforeRequest.RequestUrl, evidence.RequestUrl);
                Assert.Equal("BeforeConsent", evidence.ConsentState);
            },
            evidence =>
            {
                Assert.Equal(rejectRequest.Id, evidence.ObservationId);
                Assert.Equal("NetworkRequest", evidence.Kind);
                Assert.Equal(rejectRequest.RequestUrl, evidence.RequestUrl);
                Assert.Equal("Rejected", evidence.ConsentState);
            },
            evidence =>
            {
                Assert.Equal(acceptRequest.Id, evidence.ObservationId);
                Assert.Equal(acceptRequest.RequestUrl, evidence.RequestUrl);
                Assert.Equal(acceptRequest.ResourceType, evidence.ResourceType);
                Assert.Equal("Accepted", evidence.ConsentState);
            });
    }
}
