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

    public ScanController(ScanService scanService)
    {
        // Receive the service through dependency injection.
        _scanService = scanService;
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

            // Return null when there is no error message.
            ErrorMessage = string.IsNullOrWhiteSpace(result.ErrorMessage)
                ? null
                : result.ErrorMessage
        };

        // Return the current status with HTTP 200.
        return Ok(response);
    }
}
