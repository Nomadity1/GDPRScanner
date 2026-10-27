// Provides Stopwatch for measuring how long this stage takes.
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace GDPRScanner.Infrastructure.Diagnostics;

// Logs when a named scan stage starts and ends. A using block calls Dispose when the stage exits.
internal sealed class ScanStage : IDisposable
{
    private readonly ILogger _logger;
    // Include the same ID in both entries so logs from different scans can be distinguished.
    private readonly Guid _scanId;
    // Human-readable stage name, such as Chromium startup or Reject scenario.
    private readonly string _stage;
    // Start measuring immediately; this timer records duration but does not enforce a timeout.
    private readonly Stopwatch _timer = Stopwatch.StartNew();

    // Save the log context and write the start entry as soon as the stage is created.
    public ScanStage(ILogger logger, Guid scanId, string stage)
    {
        _logger = logger;
        _scanId = scanId;
        _stage = stage;
        logger.LogInformation("Scan {ScanId}: {Stage} started.", scanId, stage);
    }

    // End means the scope exited, including failure/cancellation, not success.
    public void Dispose() => _logger.LogInformation(
        "Scan {ScanId}: {Stage} ended after {ElapsedMs} ms.",
        _scanId, _stage, _timer.ElapsedMilliseconds);
}