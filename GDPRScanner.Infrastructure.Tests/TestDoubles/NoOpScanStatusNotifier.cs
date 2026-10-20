using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Infrastructure.Tests.TestDoubles;

// Allows worker tests to run without a SignalR connection.
// This implementation intentionally sends no notifications.
public class NoOpScanStatusNotifier : IScanStatusNotifier
{
    public Task NotifyStatusChangedAsync(
        Guid scanId,
        ScanStatus status,
        string? errorMessage,
        CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}