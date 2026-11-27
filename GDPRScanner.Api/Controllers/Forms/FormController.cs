using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.DTOs.Findings;
using GDPRScanner.Shared.DTOs.Forms;
using GDPRScanner.Shared.Responses.Forms;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Forms
{
    [ApiController]
    [Route("api/scans")]
    public sealed class FormController(
        IScanStateStore scanStateStore,
        IFormObservationStore formStore,
        IFindingStore findingStore) : ControllerBase
    {
        private readonly IScanStateStore _scanStateStore = scanStateStore;
        private readonly IFormObservationStore _formStore = formStore;
        private readonly IFindingStore _findingStore = findingStore;

        [HttpGet("{scanId:guid}/forms")]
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

                // Retrieve findings and keep only form-related rules
                var findings = await _findingStore.GetAsync(scanId, cancellationToken);
                var formFindings = findings
                    .Where(finding => finding.RuleId.StartsWith("FORM-", StringComparison.Ordinal))
                    .ToArray();

                // Build one lookup for evidence source URL resolution
                var evidenceSourceUrls = new Dictionary<Guid, string>();
                foreach (var form in observations)
                {
                    evidenceSourceUrls[form.FormId] = form.SourcePageUrl;
                    foreach (var field in form.FieldObservations)
                    {
                        evidenceSourceUrls[field.FormFieldId] = form.SourcePageUrl;
                    }
                }

                // Return the form observations as response
                return Ok(new FormObservationResponse
                {
                    ScanId = scanId,
                    Status = scan.FormStatus,
                    Observations = [.. observations.Select(form => new FormObservation
                    {
                        FormId = form.FormId,
                        PageUrl = form.SourcePageUrl,
                        Action = form.Action,
                        Method = form.Method,
                        IsStandalone = form.IsStandalone,
                        PageLanguage = form.PageLanguage,
                        LanguageFallbackFrom = form.LanguageFallbackFrom,
                        Identification = form.Identification is { } identity ? new FormIdentificationDto
                        {
                            Name = identity.Name,
                            NameSource = identity.NameSource,
                            Purpose = identity.Purpose,
                            PurposeSource = identity.PurposeSource,
                            Evidence = identity.Evidence
                        } : null,
                        PrivacyInformationCheckCompleted = form.PrivacyInformationCheckCompleted,
                        PrivacyLinkFound = form.PrivacyLinkFound,
                        PrivacyTextFound = form.PrivacyTextFound,
                        AssociationIsUnclear = form.AssociationIsUnclear,
                        PrivacyInformationUrl = form.PrivacyInformation?.PolicyUrl,
                        PrivacyInformationExcerpt = form.PrivacyInformationExcerpt,
                        FieldObservations = [.. form.FieldObservations.Select(field => new FormFieldObservationDto
                        {
                            FormFieldId = field.FormFieldId,
                            FieldName = field.FieldName,
                            HtmlId = field.HtmlId,
                            FieldType = field.FieldType,
                            Autocomplete = field.Autocomplete,
                            Placeholder = field.Placeholder,
                            Label = field.Label,
                            IsRequired = field.IsRequired,
                            RequiredSource = field.RequiredSource,
                            RequiredScope = field.RequiredScope,
                            IsVisible = field.IsVisible,
                            Category = field.Category.ToString()
                        })],
                    })],
                    Findings = [.. formFindings.Select(finding => new FindingDto
                    {
                        Id = finding.Id,
                        RuleId = finding.RuleId,
                        Type = finding.Type.ToString(),
                        Title = finding.Title,
                        Description = finding.Description,
                        FormFieldCategories = finding.FormFieldCategories,
                        Evidence = [.. finding.SupportingObservationIds.Select(id => new FindingEvidenceDto
                        {
                            ObservationId = id,
                            SourceUrl = evidenceSourceUrls.TryGetValue(id, out var sourceUrl)
                                ? sourceUrl
                                : null
                        })]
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
