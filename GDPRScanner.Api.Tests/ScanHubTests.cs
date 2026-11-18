using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.Scanning;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using GDPRScanner.Shared.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

// Exercises the real hub, group routing and notifier over TestServer WebSockets.
public class ScanHubTests
{
    [Fact]
    public async Task Subscribe_InvalidId_ReturnsError()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var socket = await Connect(factory);
        await Invoke(socket, "SubscribeToScan", "not-a-guid");
        var reply = await Receive(socket);
        Assert.Equal(3, reply.GetProperty("type").GetInt32());
        Assert.Contains("Invalid scan ID.", reply.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Subscribe_UnknownScan_CompletesWithoutJoiningGroup()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var socket = await Connect(factory);
        var id = Guid.NewGuid();
        await Subscribe(socket, id);

        // An ignored subscription must not receive updates if the scan later becomes available.
        AddScan(factory, id);
        SetStatus(factory, id, ScanStatus.Running);
        await factory.Services.GetRequiredService<IScanStatusNotifier>()
            .NotifyStatusChangedAsync(id, ScanStatus.Running, null);
        await Subscribe(socket, id);
    }

    [Fact]
    public async Task Subscriber_ReceivesOnlyItsScan_AndStopsReceivingAfterUnsubscribe()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var first = await Connect(factory);
        using var second = await Connect(factory);
        var firstId = AddScan(factory);
        var secondId = AddScan(factory);
        await Subscribe(first, firstId);
        await Subscribe(second, secondId);
        var notifier = factory.Services.GetRequiredService<IScanStatusNotifier>();

        SetStatus(factory, firstId, ScanStatus.Running);
        await notifier.NotifyStatusChangedAsync(firstId, ScanStatus.Running, null);
        var update = await Receive(first);
        Assert.Equal("ScanStatusChanged", update.GetProperty("target").GetString());
        var body = update.GetProperty("arguments")[0];
        Assert.Equal(firstId, body.GetProperty("scanId").GetGuid());
        Assert.Equal("Running", body.GetProperty("status").GetString());

        // A completion acts as a barrier: an incorrectly broadcast event would arrive first.
        await Subscribe(second, secondId);

        await Invoke(first, "UnsubscribeFromScan", firstId.ToString());
        AssertCompletion(await Receive(first));
        SetStatus(factory, firstId, ScanStatus.Completed);
        await notifier.NotifyStatusChangedAsync(firstId, ScanStatus.Completed, null);
        await Subscribe(first, secondId);
    }

    [Fact]
    public async Task FailedScanUpdate_IncludesReadableError()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var socket = await Connect(factory);
        var id = AddScan(factory);
        await Subscribe(socket, id);
        SetStatus(factory, id, ScanStatus.Failed, "The scan exceeded the time limit.");
        await factory.Services.GetRequiredService<IScanStatusNotifier>()
            .NotifyStatusChangedAsync(id, ScanStatus.Failed, "The scan exceeded the time limit.");
        var body = (await Receive(socket)).GetProperty("arguments")[0];
        Assert.Equal(id, body.GetProperty("scanId").GetGuid());
        Assert.Equal("Failed", body.GetProperty("status").GetString());
        Assert.Equal("The scan exceeded the time limit.", body.GetProperty("errorMessage").GetString());
    }

    [Fact]
    public async Task PhaseUpdate_UsesOriginalScanId_AndCanBeRecoveredThroughStatusEndpoint()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var socket = await Connect(factory);
        var id = AddScan(factory);
        var cancellation = factory.Services.GetRequiredService<GDPRScanner.Application.Services.Scanning.ScanCancellationService>();
        var state = cancellation.TryStart(id, out _)!;
        await Subscribe(socket, id);
        using var scope = factory.Services.CreateScope();
        var progress = scope.ServiceProvider.GetRequiredService<IScanProgressReporter>();
        progress.Initialize(id);
        await progress.ReportAsync(ScanPhase.RetrievingPolicy);
        var body = (await Receive(socket)).GetProperty("arguments")[0];
        Assert.Equal(id, body.GetProperty("scanId").GetGuid());
        Assert.Equal("Running", body.GetProperty("status").GetString());
        Assert.Equal("RetrievingPolicy", body.GetProperty("phase").GetString());
        Assert.True(body.GetProperty("elapsedSeconds").GetDouble() >= 0);
        Assert.Equal(state.StartedAtUtc, body.GetProperty("startedAtUtc").GetDateTime());
        var revision = body.GetProperty("revision").GetInt64();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var snapshot = JsonDocument.Parse(await client.GetStringAsync($"/api/scans/{id}/status")).RootElement;
        Assert.Equal("RetrievingPolicy", snapshot.GetProperty("phase").GetString());
        Assert.Equal(revision, snapshot.GetProperty("revision").GetInt64());

        // A delayed caller must not publish stale status with the newest phase/revision.
        await factory.Services.GetRequiredService<IScanStatusNotifier>()
            .NotifyStatusChangedAsync(id, ScanStatus.Queued, null);
        Assert.Equal("Running", (await Receive(socket)).GetProperty("arguments")[0].GetProperty("status").GetString());
        state.Status = ScanStatus.Completed;
        cancellation.Finish(state, false);
    }

    private static void SetStatus(WebApplicationFactory<Program> factory, Guid id, ScanStatus status, string? error = null)
    {
        var states = factory.Services.GetRequiredService<IScanStateStore>();
        var state = states.Get(id)!;
        state.Status = status;
        state.ErrorMessage = error;
        state.Revision++;
        states.Update(state);
    }

    private static Guid AddScan(WebApplicationFactory<Program> factory, Guid? scanId = null)
    {
        var id = scanId ?? Guid.NewGuid();
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState
        {
            Id = id, Url = "https://example.com", Status = ScanStatus.Queued,
            CreatedAtUtc = DateTime.UtcNow
        });
        return id;
    }

    private static async Task<WebSocket> Connect(WebApplicationFactory<Program> factory)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var socket = await factory.Server.CreateWebSocketClient()
            .ConnectAsync(new Uri("wss://localhost/hubs/scans"), timeout.Token);
        await Send(socket, new { protocol = "json", version = 1 });
        var handshake = await Receive(socket);
        Assert.False(handshake.TryGetProperty("error", out _));
        return socket;
    }

    private static async Task Subscribe(WebSocket socket, Guid id)
    {
        await Invoke(socket, "SubscribeToScan", id.ToString());
        AssertCompletion(await Receive(socket));
    }

    private static void AssertCompletion(JsonElement reply)
    {
        Assert.Equal(3, reply.GetProperty("type").GetInt32());
        Assert.False(reply.TryGetProperty("error", out _), reply.ToString());
    }

    private static Task Invoke(WebSocket socket, string method, string id) =>
        Send(socket, new { type = 1, invocationId = "test", target = method, arguments = new[] { id } });

    private static async Task Send(WebSocket socket, object message)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message) + "\u001e");
        await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, timeout.Token);
    }

    private static async Task<JsonElement> Receive(WebSocket socket)
    {
        // Read through the SignalR record separator without losing coalesced messages.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var bytes = new List<byte>();
        var buffer = new byte[1];
        while (true)
        {
            var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
            Assert.NotEqual(WebSocketMessageType.Close, result.MessageType);
            if (result.Count == 0) continue;
            if (buffer[0] != 0x1e) { bytes.Add(buffer[0]); continue; }
            var message = JsonSerializer.Deserialize<JsonElement>(bytes.ToArray());
            if (message.TryGetProperty("type", out var type) && type.GetInt32() == 6)
            {
                bytes.Clear(); // Ignore keep-alive pings.
                continue;
            }
            return message;
        }
    }
}
