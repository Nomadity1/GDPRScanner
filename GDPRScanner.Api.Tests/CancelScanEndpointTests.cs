using System.Net;
using System.Text.Json;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Services.Scanning;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Infrastructure.Workers;
using GDPRScanner.Shared.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace GDPRScanner.Api.Tests;

public class CancelScanEndpointTests
{
    // Keep the worker stopped so endpoint tests control when a queued job starts.
    private static WebApplicationFactory<Program> Factory() => new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            var worker = services.Single(d => d.ServiceType == typeof(IHostedService)
                && d.ImplementationType == typeof(ScanWorker));
            services.Remove(worker);
        }));

    [Theory]
    [InlineData("not-a-guid", HttpStatusCode.BadRequest)]
    [InlineData("11111111-1111-1111-1111-111111111111", HttpStatusCode.NotFound)]
    public async Task Cancel_InvalidOrMissingId_ReturnsExpectedError(string id, HttpStatusCode expected)
    {
        await using var factory = Factory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var response = await client.PostAsync($"/api/scans/{id}/cancel", null);
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(ScanStatus.Queued, "Cancelled")]
    [InlineData(ScanStatus.Completed, "Completed")]
    [InlineData(ScanStatus.Failed, "Failed")]
    [InlineData(ScanStatus.Cancelled, "Cancelled")]
    public async Task Cancel_IsIdempotent_AndPreservesFinishedScans(ScanStatus initial, string expected)
    {
        await using var factory = Factory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var id = Guid.NewGuid();
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        { Id = id, Url = "https://example.com", Status = initial });
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var response = await client.PostAsync($"/api/scans/{id}/cancel", null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(expected, json.RootElement.GetProperty("status").GetString());
            Assert.Equal(id, json.RootElement.GetProperty("scanId").GetGuid());
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("errorMessage").ValueKind);
        }
    }

    [Fact]
    public async Task CancelRunning_CancelsSharedToken_AndWaitsForWorkerConfirmation()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var id = Guid.NewGuid();
        var states = factory.Services.GetRequiredService<IScanStateStore>();
        var cancellation = factory.Services.GetRequiredService<ScanCancellationService>();
        states.Add(new ScanState { Id = id, Status = ScanStatus.Queued });
        var state = cancellation.TryStart(id, out var token)!;
        using var response = await client.PostAsync($"/api/scans/{id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(token.IsCancellationRequested);
        Assert.Equal(ScanStatus.Cancelling, states.Get(id)!.Status);
        cancellation.Finish(state, false);
        using var status = await client.GetAsync($"/api/scans/{id}/status");
        Assert.Contains("Cancelled", await status.Content.ReadAsStringAsync());
    }
}
