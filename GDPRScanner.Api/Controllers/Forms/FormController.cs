using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Infrastructure.Scanning.Forms;
using GDPRScanner.Application.Services.Scanning;
using GDPRScanner.Shared.DTOs.Forms;
using GDPRScanner.Shared.Responses.Forms;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Forms
{
    [ApiController]
    [Route("api/scans")]
    public sealed class FormController(IFormScanner formScanner, IScanStateStore scanStateStore) : ControllerBase
    {
        //private readonly IFormScanner _formScanner = formScanner;
        //private readonly IScanStateStore _scanStateStore = scanStateStore;

        [HttpGet("{scanId}/forms")]
        [ProducesResponseType(typeof(FormObservationResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<FormObservationResponse>> Get(Guid scanId, CancellationToken cancellationToken)
        {
            // Check if scan is available 
            var scan = scanStateStore.Get(scanId);
            if (scan is null)
            {
                return NotFound(new { message = "Scan not found." });
            }

            // Retrieve the scan observations through the form scanner service
            var observations = await formScanner.ScanFormsAsync(scanId, scan.Url, cancellationToken);
            if (observations is null)
            {
                return NotFound(new { message = "No observation was detected." });
            }

            // Return the form observations as response 
            return Ok(new FormObservationResponse
            {
                ScanId = scanId,
                Observations = observations.Select(form => new FormObservationDto
                {
                    FormId = form.FormId,
                    PageUrl = form.SourcePageUrl,
                    Action = form.Action,
                    Method = form.Method,
                    FieldObservations = form.FieldObservations.Select(field => new FormFieldObservationDto
                    {
                        FieldName = field.FieldName,
                        HtmlId = field.HtmlId,
                        Type = field.Type,
                        Autocomplete = field.Autocomplete,
                        Placeholder = field.Placeholder,
                        Label = field.Label,
                        Category = field.Category.ToString()
                    }).ToArray(),
                    //PrivacyInformation = form.PrivacyInformation is null ? null : new PrivacyPolicyObservationDto
                    //{
                    //    Url = form.PrivacyInformation.Url,
                    //    Title = form.PrivacyInformation.Title,
                    //    Description = form.PrivacyInformation.Description
                    //}
                }).ToArray()
            });
        }
    }
}
