using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Services.Scanning;
using GDPRScanner.Shared.Enums;
using Microsoft.Extensions.Logging;

namespace GDPRScanner.Infrastructure.Diagnostics;

// One instance per scan scope: policy fetching and website scanning report to the same original scan.
public sealed class ScanProgressReporter(
    ScanCancellationService cancellation,
    IScanStatusNotifier notifier,
    ILogger<ScanProgressReporter> logger) : IScanProgressReporter
{
    private Guid? _scanId;
    public void Initialize(Guid scanId) => _scanId = scanId;

    public async Task ReportAsync(ScanPhase phase, CancellationToken cancellationToken = default)
    {
        // Do not publish late work after cancellation; browser cleanup reports without the cancelled token.
        if (_scanId is not { } id || cancellationToken.IsCancellationRequested) return;
        var state = cancellation.UpdateProgress(id, phase);
        if (state is null) return;
        using var deliveryTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        try
        {
            await notifier.NotifyStatusChangedAsync(id, state.Status, state.ErrorMessage, deliveryTimeout.Token)
                .WaitAsync(deliveryTimeout.Token);
        }
        catch (Exception error)
        {
            // Progress is informational. A failed live update must never fail a scan or block browser cleanup.
            logger.LogWarning(error, "Could not publish phase {Phase} for scan {ScanId}.", phase, id);
        }
    }
}
