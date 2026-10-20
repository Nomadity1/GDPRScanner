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
    [Theory]
    [InlineData("not-a-guid", "Invalid scan ID.")]
    [InlineData("00000000-0000-0000-0000-000000000001", "Scan not found.")]
    public async Task Subscribe_InvalidOrUnknownId_ReturnsError(string id, string message)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var socket = await Connect(factory);
        await Invoke(socket, "SubscribeToScan", id);
        var reply = await Receive(socket);
        Assert.Equal(3, reply.GetProperty("type").GetInt32());
        Assert.Contains(message, reply.GetProperty("error").GetString());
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
        await factory.Services.GetRequiredService<IScanStatusNotifier>()
            .NotifyStatusChangedAsync(id, ScanStatus.Failed, "The scan exceeded the time limit.");
        var body = (await Receive(socket)).GetProperty("arguments")[0];
        Assert.Equal(id, body.GetProperty("scanId").GetGuid());
        Assert.Equal("Failed", body.GetProperty("status").GetString());
        Assert.Equal("The scan exceeded the time limit.", body.GetProperty("errorMessage").GetString());
    }

    private static Guid AddScan(WebApplicationFactory<Program> factory)
    {
        var id = Guid.NewGuid();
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
