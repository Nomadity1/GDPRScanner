using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Shared.Enums;
using GDPRScanner.Shared.Responses.Cookies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

public sealed class CookieInformationEndpointTests
{
    private const string ScanUrl = "https://example.com/";
    private const string SourceUrl = "https://example.com/home";
    private const string InformationUrl = "https://example.com/cookies";

    [Theory]
    [InlineData(ScanStatus.Completed, "Found", "Found")]
    [InlineData(ScanStatus.Completed, "NotDetected", "NotDetected")]
    [InlineData(ScanStatus.Completed, "CouldNotCheck", "CouldNotCheck")]
    [InlineData(ScanStatus.Completed, null, null)]
    [InlineData(ScanStatus.Running, null, null)]
    [InlineData(ScanStatus.Cancelled, "Found", null)]
    public async Task Get_ReturnsOnlyTheConfirmedObservation(
        ScanStatus status, string? storedDetection, string? expectedDetection)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory);
        var scanId = Guid.NewGuid();
        var observation = storedDetection switch
        {
            "Found" => CookieInformationObservation.Found(SourceUrl, InformationUrl, "Cookie Policy"),
            "NotDetected" => CookieInformationObservation.NotDetected(SourceUrl),
            "CouldNotCheck" => CookieInformationObservation.CouldNotCheck(SourceUrl),
            _ => null
        };
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        {
            Id = scanId,
            Url = ScanUrl,
            Status = status,
            CookieInformationObservation = observation
        });

        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        jsonOptions.Converters.Add(new JsonStringEnumConverter());
        var result = await client.GetFromJsonAsync<CookieInformationResponse>(
            $"/api/scans/{scanId}/cookie-information", jsonOptions);

        Assert.NotNull(result);
        Assert.Equal(scanId, result.ScanId);
        Assert.Equal(ScanUrl, result.ScannedUrl);
        Assert.Equal(status, result.Status);
        Assert.Equal(expectedDetection, result.CookieInformation?.DetectionStatus);
        if (expectedDetection is not null)
        {
            Assert.Equal(SourceUrl, result.CookieInformation!.SourcePageUrl);
            Assert.Equal(observation!.InformationUrl, result.CookieInformation.InformationUrl);
            Assert.Equal(observation.MatchedLinkText, result.CookieInformation.MatchedLinkText);
        }
    }

    [Fact]
    public async Task Get_UnknownScan_ReturnsNotFound()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory);
        using var result = await client.GetAsync($"/api/scans/{Guid.NewGuid()}/cookie-information");

        Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
