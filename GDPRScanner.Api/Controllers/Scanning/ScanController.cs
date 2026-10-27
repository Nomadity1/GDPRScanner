using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.Responses.Scanning;
using GDPRScanner.Application.Services.Scanning;
using GDPRScanner.Shared.Requests;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Scanning;

[ApiController]
[Route("api/scans")]
public class ScanController : ControllerBase
{
    private readonly ScanService _scanService;
    private readonly IScanStatusNotifier _notifier;
    private readonly ILogger<ScanController> _logger;

    public ScanController(ScanService scanService, IScanStatusNotifier notifier, ILogger<ScanController> logger)
    {
        // Receive the service through dependency injection.
        _scanService = scanService;
        _notifier = notifier;
        _logger = logger;
    }

    // Endpoint for receiving URL scan requests
    // POST api/scans
    [HttpPost]
    public async Task<ActionResult<StartScanResponse>> StartScan([FromBody] StartScanRequest request)
    {
        try
        {
            var result = await _scanService.StartScanAsync(request.Url);
            return Ok(new StartScanResponse
            {
                ScanId = result.ScanId,
                Status = result.Status
            });
        }
        catch (ArgumentException)
        {
            return BadRequest(new
            {
                message = "Invalid scan URL."
            });
        }
    }

    // Idempotent: return the current status if this scan is already finished or being cancelled.
    [HttpPost("{scanId}/cancel")]
    public async Task<ActionResult<ScanStatusResponse>> Cancel(string scanId)
    {
        if (!Guid.TryParse(scanId, out var id))
            return BadRequest(new { message = "Invalid scan ID." });
        var state = _scanService.CancelScan(id);
        if (state is null) return NotFound(new { message = "Scan not found." });

        // Cancellation remains accepted even if delivery of a live update fails.
        using var notificationTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await _notifier.NotifyStatusChangedAsync(id, state.Status, state.ErrorMessage, notificationTimeout.Token)
                .WaitAsync(notificationTimeout.Token);
        }
        catch (Exception error)
        {
            _logger.LogWarning(error, "Could not publish cancellation status for scan {ScanId}.", id);
        }
        var current = _scanService.GetScanStatus(id)!;
        return Ok(new ScanStatusResponse
        {
            ScanId = id, Status = current.Status,
            Phase = current.Phase, StartedAtUtc = current.StartedAtUtc,
            CompletedAtUtc = current.CompletedAtUtc, Revision = current.Revision,
            ErrorMessage = string.IsNullOrEmpty(current.ErrorMessage) ? null : current.ErrorMessage
        });
    }

    [HttpGet("{scanId}/status")]
    public ActionResult<ScanStatusResponse> GetStatus(string scanId)
    {
        // Check that the supplied ID has a valid GUID format.
        if (!Guid.TryParse(scanId, out var parsedScanId))
        {
            return BadRequest(new
            {
                message = "Invalid scan ID."
            });
        }

        // Ask the application service for the current scan status.
        var result = _scanService.GetScanStatus(parsedScanId);

        // A valid ID does not necessarily belong to an existing scan.
        if (result is null)
    {
            return NotFound(new
        {
                message = "Scan not found."
            });
        }

        // Map the application result to the API response.
        var response = new ScanStatusResponse
        {
            ScanId = result.ScanId,
            Status = result.Status,
            Phase = result.Phase,
            StartedAtUtc = result.StartedAtUtc,
            CompletedAtUtc = result.CompletedAtUtc,
            Revision = result.Revision,

            // Return null when there is no error message.
            ErrorMessage = string.IsNullOrWhiteSpace(result.ErrorMessage)
                ? null
                : result.ErrorMessage
        };

        // Return the current status with HTTP 200.
        return Ok(response);
    }
}
