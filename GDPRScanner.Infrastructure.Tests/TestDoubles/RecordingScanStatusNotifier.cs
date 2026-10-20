using GDPRScanner.Application.Abstractions.Scanning;
using System.Threading.Channels;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Infrastructure.Tests.TestDoubles;

// Records status notifications so tests can inspect them.
public class RecordingScanStatusNotifier : IScanStatusNotifier
{
    private readonly Channel<StatusNotification> _notifications =
        Channel.CreateUnbounded<StatusNotification>();

    public Task NotifyStatusChangedAsync(
        Guid scanId,
        ScanStatus status,
        string? errorMessage,
        CancellationToken cancellationToken = default)
    {
        // Record the notification instead of sending it through SignalR.
        var notification = new StatusNotification(
            scanId,
            status,
            errorMessage);

        return _notifications.Writer
            .WriteAsync(notification, cancellationToken)
            .AsTask();
    }

    public async Task<StatusNotification> ReadNextAsync(
        CancellationToken cancellationToken = default)
    {
        // Wait for the next notification recorded by the worker.
        return await _notifications.Reader.ReadAsync(cancellationToken);
    }
}

// Stores the values included in one status notification.
public record StatusNotification(
    Guid ScanId,
    ScanStatus Status,
    string? ErrorMessage);