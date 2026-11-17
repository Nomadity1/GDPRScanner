using GDPRScanner.Application.Services.Scanning;
using Microsoft.AspNetCore.SignalR;

namespace GDPRScanner.Api.Hubs;

// Manages subscriptions to scan status updates.
public class ScanHub : Hub
{
    private readonly ScanService _scanService;
    private readonly ILogger<ScanHub> _logger;

    public ScanHub(ScanService scanService, ILogger<ScanHub> logger)
    {
        _scanService = scanService;
        _logger = logger;
    }

    public async Task SubscribeToScan(string scanId)
    {
        // Validate the ID before using it.
        if (!Guid.TryParse(scanId, out var parsedScanId))
        {
            throw new HubException("Invalid scan ID.");
        }

        // Allow race-safe subscription behavior: clients may reconnect or
        // attempt to subscribe before a freshly started scan is visible.
        var scan = _scanService.GetScanStatus(parsedScanId);
        if (scan is null)
        {
            _logger.LogInformation(
                "Ignoring subscription for missing scan {ScanId}. ConnectionId={ConnectionId}",
                parsedScanId,
                Context.ConnectionId);
            return;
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
