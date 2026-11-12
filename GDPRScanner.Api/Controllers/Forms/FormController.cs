using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Shared.DTOs.Forms;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Forms
{
    [ApiController]
    [Route("api/scans/{scanId}/forms")]
    public sealed class FormController : ControllerBase
    {
        private readonly IFormScanner _formScanner;
        public FormController(IFormScanner formScanner)
        {
            _formScanner = formScanner;
        }

        [HttpGet]
        [ProducesResponseType(typeof(IReadOnlyList<FormObservationDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<FormObservationDto>>> Get(Guid scanId, CancellationToken cancellationToken)
        {
            // Retrieve the scan result from the database or cache
            var scanResult = await GetScanResultAsync(scanId, cancellationToken);
            if (scanResult is null)
            {
                return NotFound(new { message = "Scan not found." });
            }
            // Return the form observations
            return Ok(scanResult.FormObservations);
        }
        private Task<WebsiteScanResult?> GetScanResultAsync(Guid scanId, CancellationToken cancellationToken)
        {
            // Implement logic to retrieve the scan result from your data source
            throw new NotImplementedException();
        }
    }
}
