using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Application.Abstractions.Scanning;

public interface IScanStatusNotifier
{
    // Notify subscribers that a scan's status has changed.
    Task NotifyStatusChangedAsync(
        Guid scanId,
        ScanStatus status,
        string? errorMessage,
        CancellationToken cancellationToken = default);
}