using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.Scanning;
using System.Net.Http.Json;
using GDPRScanner.Shared.Enums;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace GDPRScanner.Api.Tests;

public class ScanStatusEndpointTests
{
    [Fact]
    public async Task GetStatus_WhenScanDoesNotExist_ReturnsNotFound()
    {
        // Arrange: start the API in an isolated test environment.
        await using var factory = new WebApplicationFactory<Program>();

        // Use HTTPS to avoid redirects from HTTPS middleware.
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        // Create an ID that has not been added to the scan store.
        var unknownScanId = Guid.NewGuid();

        // Act: request the status of the unknown scan.
        using var response = await client.GetAsync(
            $"/api/scans/{unknownScanId}/status");

        // Assert: verify that the API returns HTTP 404.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetStatus_WhenScanIdIsInvalid_ReturnsBadRequest()
    {
        // Arrange: start the API in an isolated test environment.
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        // Act: send an ID that is not a valid GUID.
        using var response = await client.GetAsync(
            "/api/scans/abc/status");

        // Assert: verify that the API returns HTTP 400.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(ScanStatus.Queued, "Queued")]
    [InlineData(ScanStatus.Running, "Running")]
    [InlineData(ScanStatus.Completed, "Completed")]
    public async Task GetStatus_WhenScanExists_ReturnsOkWithCurrentStatus(
        ScanStatus status,
        string expectedStatus)
    {
        // Arrange: start the API in an isolated test environment.
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var scanId = Guid.NewGuid();

        // Access the same store that the API uses in this test.
        var store = factory.Services
            .GetRequiredService<IScanStateStore>();

        // Add a scan with the status supplied by InlineData.
        store.Add(new ScanState
        {
            Id = scanId,
            Url = "https://example.com",
            Status = status,
            CreatedAtUtc = DateTime.UtcNow
        });

        // Act: request the status of the existing scan.
        using var response = await client.GetAsync(
            $"/api/scans/{scanId}/status");

        // Assert: verify that the request succeeds.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Read the JSON returned by the API.
        var body = await response.Content
            .ReadFromJsonAsync<System.Text.Json.JsonElement>();

        // Verify that the response identifies the correct scan.
        Assert.Equal(
            scanId,
            body.GetProperty("scanId").GetGuid());

        // Verify that the status is returned as the expected text.
        Assert.Equal(
            expectedStatus,
            body.GetProperty("status").GetString());

        // Verify that no error message is returned.
        Assert.Equal(
            System.Text.Json.JsonValueKind.Null,
            body.GetProperty("errorMessage").ValueKind);
    }

    [Theory]
    [InlineData("The scan exceeded the time limit.")]
    [InlineData("The website denied the scanner access (HTTP 403). Automated visits may be restricted.")]
    public async Task GetStatus_WhenScanFailed_ReturnsStatusAndErrorMessage(string errorMessage)
    {
        // Arrange: start the API in an isolated test environment.
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var scanId = Guid.NewGuid();

        var store = factory.Services
            .GetRequiredService<IScanStateStore>();

        // Add a failed scan with a known user-friendly error message.
        store.Add(new ScanState
        {
            Id = scanId,
            Url = "https://example.com",
            Status = ScanStatus.Failed,
            CreatedAtUtc = DateTime.UtcNow,
            ErrorMessage = errorMessage
        });

        // Act: request the status of the failed scan.
        using var response = await client.GetAsync(
            $"/api/scans/{scanId}/status");

        // Assert: retrieving the status succeeds even though the scan failed.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content
            .ReadFromJsonAsync<System.Text.Json.JsonElement>();

        Assert.Equal(scanId, body.GetProperty("scanId").GetGuid());
        Assert.Equal("Failed", body.GetProperty("status").GetString());
        Assert.Equal(
            errorMessage,
            body.GetProperty("errorMessage").GetString());
    }
}