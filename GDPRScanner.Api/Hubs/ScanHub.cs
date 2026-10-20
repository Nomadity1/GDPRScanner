using GDPRScanner.Application.Services.Scanning;
using Microsoft.AspNetCore.SignalR;

namespace GDPRScanner.Api.Hubs;

// Manages subscriptions to scan status updates.
public class ScanHub : Hub
{
    private readonly ScanService _scanService;

    public ScanHub(ScanService scanService)
    {
        _scanService = scanService;
    }

    public async Task SubscribeToScan(string scanId)
    {
        // Validate the ID before using it.
        if (!Guid.TryParse(scanId, out var parsedScanId))
        {
            throw new HubException("Invalid scan ID.");
        }

        // Only allow subscriptions to existing scans.
        var scan = _scanService.GetScanStatus(parsedScanId);

        if (scan is null)
        {
            throw new HubException("Scan not found.");
        }

        // Add this connection to the group for the requested scan.
        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            GetGroupName(parsedScanId),
            Context.ConnectionAborted);
    }

    public async Task UnsubscribeFromScan(string scanId)
    {
        // Validate the ID before removing the subscription.
        if (!Guid.TryParse(scanId, out var parsedScanId))
        {
            throw new HubException("Invalid scan ID.");
        }

        // Allow leaving the group even if the scan has been removed.
        await Groups.RemoveFromGroupAsync(
            Context.ConnectionId,
            GetGroupName(parsedScanId),
            Context.ConnectionAborted);
    }

    public static string GetGroupName(Guid scanId)
    {
        // Use the same group name format for subscriptions and updates.
        return $"scan:{scanId:D}";
    }
}