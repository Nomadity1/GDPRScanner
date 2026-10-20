using GDPRScanner.Shared.Responses.Scanning;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Api.Hubs;
using GDPRScanner.Shared.Enums;
using Microsoft.AspNetCore.SignalR;

namespace GDPRScanner.Api.Notifications;

// Sends scan status updates to connections following a specific scan.
public class SignalRScanStatusNotifier : IScanStatusNotifier
{
    private readonly IHubContext<ScanHub> _hubContext;

    public SignalRScanStatusNotifier(IHubContext<ScanHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task NotifyStatusChangedAsync(
        Guid scanId,
        ScanStatus status,
        string? errorMessage,
        CancellationToken cancellationToken = default)
    {
        // Use the same response structure as the status endpoint.
        var response = new ScanStatusResponse
        {
            ScanId = scanId,
            Status = status,
            ErrorMessage = errorMessage
        };

        // Send the update only to connections following this scan.
        await _hubContext.Clients
            .Group(ScanHub.GetGroupName(scanId))
            .SendAsync(
                "ScanStatusChanged",
                response,
                cancellationToken);
    }
}