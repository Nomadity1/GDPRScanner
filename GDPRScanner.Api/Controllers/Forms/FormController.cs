using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.DTOs.Forms;
using GDPRScanner.Shared.Responses.Forms;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Forms
{
    [ApiController]
    [Route("api/scans")]
    public sealed class FormController(IScanStateStore scanStateStore, IFormObservationStore formStore) : ControllerBase
    {
        private readonly IScanStateStore _scanStateStore = scanStateStore;
        private readonly IFormObservationStore _formStore = formStore;

        [HttpGet("{scanId}/forms")]
        [ProducesResponseType(typeof(FormObservationResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<FormObservationResponse>> Get(Guid scanId, CancellationToken cancellationToken)
        {
            // Check if scan is available 
            var scan = _scanStateStore.Get(scanId);
            if (scan is null)
            {
                return NotFound(new { message = "Scan not found." });
            }

            try
            {
                // Retrieve observations from form observation storage
                var observations = await _formStore.GetFormObservationsAsync(scanId, cancellationToken);
                if (observations.Count == 0)
                {
                    return Ok(new FormObservationResponse
                    {
                        ScanId = scanId,
                        Observations = [],
                    });
                }

                // Return the form observations as response 
                return Ok(new FormObservationResponse
                {
                    ScanId = scanId,
                    Observations = [.. observations.Select(form => new FormObservationDto
                    {
                        FormId = form.FormId,
                        PageUrl = form.SourcePageUrl,
                        Action = form.Action,
                        Method = form.Method,
                        FieldObservations = [.. form.FieldObservations.Select(field => new FormFieldObservationDto
                        {
                            FormFieldId = field.FormFieldId,
                            FieldName = field.FieldName,
                            HtmlId = field.HtmlId,
                            FieldType = field.FieldType,
                            Autocomplete = field.Autocomplete,
                            Placeholder = field.Placeholder,
                            Label = field.Label,
                            Category = field.Category.ToString()
                        })],
                    })]
                });
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                // Treat client-aborted polling/fetch requests as non-errors.
                return new EmptyResult();
            }
        }
    }
}
