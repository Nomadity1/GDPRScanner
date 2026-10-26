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
    private readonly IScanStateStore _states;

    public SignalRScanStatusNotifier(IHubContext<ScanHub> hubContext, IScanStateStore states)
    {
        _hubContext = hubContext;
        _states = states;
    }

    public async Task NotifyStatusChangedAsync(
        Guid scanId,
        ScanStatus status,
        string? errorMessage,
        CancellationToken cancellationToken = default)
    {
        // Read one current snapshot so delayed sends cannot pair an old status with a newer revision.
        var state = _states.Get(scanId);
        // Use the same response structure as the status endpoint.
        var response = new ScanStatusResponse
        {
            ScanId = scanId,
            Status = state?.Status ?? status,
            ErrorMessage = state is null ? errorMessage : state.ErrorMessage,
            Phase = state?.Phase,
            StartedAtUtc = state?.StartedAtUtc,
            CompletedAtUtc = state?.CompletedAtUtc,
            Revision = state?.Revision ?? 0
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