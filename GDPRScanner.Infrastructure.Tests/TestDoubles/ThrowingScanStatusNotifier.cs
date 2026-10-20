using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Infrastructure.Tests.TestDoubles;

// Simulates a notification failure to test the worker's error handling.
public class ThrowingScanStatusNotifier : IScanStatusNotifier
{
    public Task NotifyStatusChangedAsync(
        Guid scanId,
        ScanStatus status,
        string? errorMessage,
        CancellationToken cancellationToken = default)
    {
        return Task.FromException(
            new InvalidOperationException(
                "Simulated notification failure."));
    }
}