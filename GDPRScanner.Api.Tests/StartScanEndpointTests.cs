using GDPRScanner.Application.Abstractions;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Shared.Enums;
using GDPRScanner.Shared.Requests;
using GDPRScanner.Shared.Responses;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit; 

namespace GDPRScanner.Api.Tests;

public class StartScanEndpointTests
{
    // Test valid URL
    [Fact]
    public async Task StartScan_WhenUrlIsValid_ReturnsOk()
    {
        // Arrange: 
        // Create a WebApplicationFactory to host the API in-memory
        await using var factory = new WebApplicationFactory<Program>();
        
        // Create a client to send requests to the API
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        // Create a StartScanRequest with a valid URL
        var request = new StartScanRequest
        {
            Url = "https://example.com"
        };

        // Act: 
        // Send a POST request to the /api/scans endpoint with the request body
        using var response = await client.PostAsJsonAsync(
            "/api/scans",
            request);

        // Assert: 
        // Check that the response status code is OK (200)
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        Console.WriteLine(json);
    }

    // Test return of ScanId
    [Fact]
    public async Task StartScan_WhenUrlIsValid_ReturnsScanId()
    {
        // Arrange: 
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var request = new StartScanRequest
        {
            Url = "https://example.com"
        };

        // Act: 
        using var response = await client.PostAsJsonAsync(
            "/api/scans",
            request);

        // Assert: 
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content
          .ReadFromJsonAsync<System.Text.Json.JsonElement>();

        // Assert: 
        Assert.NotEqual(Guid.Empty, body.GetProperty("scanId").GetGuid());
    }

    // Test return of initial status i.e. "Queued" 
    [Fact]
    public async Task StartScan_WhenUrlIsValid_ReturnsQueuedStatus()
    {
        // Arrange: 
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var request = new StartScanRequest
        {
            Url = "https://example.com"
        };

        var jsonOptions = new JsonSerializerOptions();
        jsonOptions.Converters.Add(new JsonStringEnumConverter());

        // Act
        using var response = await client.PostAsJsonAsync(
            "/api/scans",
            request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);  

        var body = await response.Content
            .ReadFromJsonAsync<StartScanResponse>(jsonOptions);

        Assert.NotNull(body);
        Assert.Equal(ScanStatus.Queued, body.Status);
    }

    // Test of invalid URL
    [Theory]
    [InlineData("not-a-url")]
    [InlineData("")]
    [InlineData("example.com")]
    public async Task StartScan_WhenUrlIsInvalid_ReturnsBadRequest(
    string url)
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var request = new StartScanRequest
        {
            Url = url
        };

        // Act
        using var response = await client.PostAsJsonAsync(
            "/api/scans",
            request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // Test of unsupported protocol i.e. not HTTP or HTTPS
    [Theory]
    [InlineData("ftp://example.com")]
    [InlineData("file:///test.html")]
    public async Task StartScan_WhenProtocolIsUnsupported_ReturnsBadRequest(
    string url)
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var request = new StartScanRequest
        {
            Url = url
        };

       // Act
        using var response = await client.PostAsJsonAsync(
            "/api/scans",
            request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
