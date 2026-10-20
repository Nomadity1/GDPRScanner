using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Consent;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Scanning;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GDPRScanner.Shared.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

public class ConsentEndpointTests
{
    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

    private static Guid SeedScan(WebApplicationFactory<Program> factory, ScanStatus status)
    {
        var id = Guid.NewGuid();
        // Seed metadata directly; these API tests never enqueue a browser scan.
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        {
            Id = id,
            Url = "https://example.com",
            Status = status,
            ErrorMessage = status == ScanStatus.Failed ? "Scan failed." : null
        });
        return id;
    }

    [Theory]
    [InlineData("invalid", HttpStatusCode.BadRequest)]
    [InlineData("11111111-1111-1111-1111-111111111111", HttpStatusCode.NotFound)]
    public async Task Get_InvalidOrUnknownScan_ReturnsExpectedError(string id, HttpStatusCode expected)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        using var response = await client.GetAsync($"/api/scans/{id}/consent");
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(ScanStatus.Queued)]
    [InlineData(ScanStatus.Running)]
    [InlineData(ScanStatus.Completed)]
    [InlineData(ScanStatus.Failed)]
    public async Task Get_NoObservation_ReturnsNullConsentAndActualScanStatus(ScanStatus status)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, status);

        using var response = await client.GetAsync($"/api/scans/{id}/consent");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, body.GetProperty("scanId").GetGuid());
        Assert.Equal("https://example.com", body.GetProperty("scannedUrl").GetString());
        Assert.Equal(status.ToString(), body.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("consent").ValueKind);
        Assert.Equal(status == ScanStatus.Failed ? "Scan failed." : null,
            body.GetProperty("errorMessage").GetString());
    }

    [Theory]
    [InlineData(ConsentDetectionStatus.Detected, true, true)]
    [InlineData(ConsentDetectionStatus.Detected, true, false)]
    [InlineData(ConsentDetectionStatus.Detected, false, true)]
    [InlineData(ConsentDetectionStatus.NotDetected, false, false)]
    [InlineData(ConsentDetectionStatus.Failed, false, false)]
    public async Task Get_StoredObservation_ReturnsDetectionEvidence(
        ConsentDetectionStatus status, bool accept, bool reject)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = Client(factory);
        var id = SeedScan(factory, ScanStatus.Completed);
        var observation = new ConsentObservation
        {
            ScanId = id,
            SourcePageUrl = "https://example.com/redirected",
            ObservedAtUtc = new DateTimeOffset(2026, 10, 16, 10, 0, 0, TimeSpan.Zero),
            DetectionStatus = status,
            AcceptControlDetected = accept,
            RejectControlDetected = reject,
            ErrorMessage = status == ConsentDetectionStatus.Failed
                ? "Consent detection could not be completed."
                : null
        };
        await factory.Services.GetRequiredService<IConsentObservationStore>().SaveAsync(observation);

        using var response = await client.GetAsync($"/api/scans/{id}/consent");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        // Detection failure does not turn a completed website scan into a failed scan.
        Assert.Equal("Completed", body.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("errorMessage").ValueKind);
        var consent = body.GetProperty("consent");
        Assert.Equal(observation.Id, consent.GetProperty("id").GetGuid());
        Assert.Equal(id, consent.GetProperty("scanId").GetGuid());
        Assert.Equal(observation.SourcePageUrl, consent.GetProperty("sourcePageUrl").GetString());
        Assert.Equal(observation.ObservedAtUtc, consent.GetProperty("observedAtUtc").GetDateTimeOffset());
        Assert.Equal(status.ToString(), consent.GetProperty("detectionStatus").GetString());
        Assert.Equal(accept, consent.GetProperty("acceptControlDetected").GetBoolean());
        Assert.Equal(reject, consent.GetProperty("rejectControlDetected").GetBoolean());
        Assert.Equal(observation.ErrorMessage, consent.GetProperty("errorMessage").GetString());
        Assert.False(consent.TryGetProperty("acceptSelector", out _));
        Assert.False(consent.TryGetProperty("rejectSelector", out _));

        // A different scan must not receive this scan's consent evidence.
        var otherId = SeedScan(factory, ScanStatus.Completed);
        using var other = await client.GetAsync($"/api/scans/{otherId}/consent");
        var otherBody = await other.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, otherBody.GetProperty("consent").ValueKind);
    }
}
