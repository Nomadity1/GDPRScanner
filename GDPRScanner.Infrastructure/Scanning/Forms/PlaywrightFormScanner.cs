using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Infrastructure.Abstractions.Forms;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Forms
{
    // Implementation of IPlaywrightFormScanner
    // Scanner identifies forms and collect form metadata
    public sealed class PlaywrightFormScanner : IPlaywrightFormScanner
    {
        // Dependency injection: interface to classification service
        private readonly IFormFieldClassifier _classifier;

        public PlaywrightFormScanner(IFormFieldClassifier classifier)
        {
            _classifier = classifier;
        }

        // Implement IPlaywrightFormScanner interface to scan forms on a website and collect form metadata
        public async Task<IReadOnlyList<FormObservation>> ScanPageAsync(
            Guid scanId, 
            IPage page, 
            string pageUrl, 
            CancellationToken cancellationToken = default)
        {
            // Cancel if input are not validated 
            ArgumentNullException.ThrowIfNull(page);
            if (string.IsNullOrWhiteSpace(pageUrl))
            {
                throw new ArgumentException("Page URL cannot be null or whitespace.", nameof(pageUrl));
            }

            cancellationToken.ThrowIfCancellationRequested();

            // List for collecting observations
            var formObservationList = new List<FormObservation>();

            // Locate all forms on a website
            var forms = page.Locator("form");

            // Count forms
            var formCount = await forms.CountAsync();

            // COLLECT FORMS

            for (var i = 0; i < formCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Get the form at index i
                var form = forms.Nth(i);

                // Create an observation (FormObservation object)
                var formObservation = new FormObservation
                {
                    ScanId = scanId,
                    SourcePageUrl = pageUrl,
                    Action = await GetFormActionAsync(form, pageUrl),
                    Method = await GetFormMethodAsync(form),
                    FieldObservations = []
                };

                // COLLECT FIELDS THAT BELONG TO ACTUAL <FORM> ELEMENTS

                // Locate all input, textarea, and select elements within the form
                var fields = form.Locator("input, textarea, select");

                // Count fields
                var fieldCount = await fields.CountAsync();

                // Create observations for each field 
                for (var j = 0; j < fieldCount; j++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    // Get the field at index j
                    var field = fields.Nth(j);

                    // Create a FormFieldObservation for the field
                    var fieldObservation = await CreateFieldObservationAsync(
                        scanId,
                        field,
                        page,
                        cancellationToken);

                    // Add the field observation to the form observation
                    formObservation.FieldObservations.Add(fieldObservation);
                }
                // Add the form observation to the list of form observations
                formObservationList.Add(formObservation);
            }

            // COLLECT FIELDS THAT ARE NOT INSIDE ANY <FORM> ELEMENT

            // Keep them in a separate synthetic observation so grouped form fields remain unchanged
            var detachedFieldLocator = page.Locator(
                "xpath=//input[not(ancestor::form)] | //textarea[not(ancestor::form)] | //select[not(ancestor::form)]");
            var detachedFieldCount = await detachedFieldLocator.CountAsync();

            if (detachedFieldCount > 0)
            {
                var detachedObservation = new FormObservation
                {
                    ScanId = scanId,
                    SourcePageUrl = pageUrl,
                    Action = null,
                    Method = null,
                    IsStandalone = true,
                    FieldObservations = []
                };

                for (var i = 0; i < detachedFieldCount; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var field = detachedFieldLocator.Nth(i);
                    var fieldObservation = await CreateFieldObservationAsync(
                        scanId,
                        field,
                        page,
                        cancellationToken);
                    detachedObservation.FieldObservations.Add(fieldObservation);
                }

                formObservationList.Add(detachedObservation);
            }

            return formObservationList;
        }

        // --------------------------------------------
        // -------------- HELPER METHODS --------------
        // --------------------------------------------

        // ... to get the action attribute of a form
        private static async Task<string> GetFormActionAsync(ILocator form, string pageUrl)
        {
            var action = await form.GetAttributeAsync("action");

            if (string.IsNullOrWhiteSpace(action)) return new Uri(pageUrl).AbsoluteUri;

            if (Uri.TryCreate(new Uri(pageUrl), action, out var actionUri))
            {
                return actionUri.AbsoluteUri;
            }
            return action;
        }
        // ... to get the method attribute of a form
        private static async Task<string> GetFormMethodAsync(ILocator form)
        {
            var method = await form.GetAttributeAsync("method");

            return string.IsNullOrWhiteSpace(method)
                ? "GET"
                : method.Trim().ToUpperInvariant();
        }
        // ... to get the type of a field
        private static async Task<string> GetFieldTypeAsync(ILocator field)
        {
            // Collect tag names for type identification 
            var tagName = await field.EvaluateAsync<string>("element => element.tagName.toLowerCase()");
            // Text areas
            if (tagName == "textarea") return "textarea";
            // Selection fields
            if (tagName == "select")
            {
                // Multiple choice selection fields
                var isMultiple = await field.GetAttributeAsync("multiple");
                return isMultiple != null ? "select-multiple" : "select-one";
            }
            // Free text input fields
            var type = await field.GetAttributeAsync("type");
            return string.IsNullOrWhiteSpace(type) ? "text" : type.Trim().ToLowerInvariant();
        }
        // ... to get the label associated with a field
        private static async Task<string?> GetFieldLabelAsync(ILocator field, IPage page)
        {
            var id = await field.GetAttributeAsync("id");

            if (!string.IsNullOrWhiteSpace(id))
            {
                var labels = page.Locator($"label[for='{id}']");
                var labelCount = await labels.CountAsync();

                for (var i = 0; i < labelCount; i++)
                {
                    var labelText = (await labels.Nth(i).InnerTextAsync()).Trim();
                    if (!string.IsNullOrWhiteSpace(labelText))
                    {
                        return labelText;
                    }
                }
            }

            var parentLabel = field.Locator("xpath=ancestor::label[1]");
            if (await parentLabel.CountAsync() > 0)
            {
                var parentLabelText = (await parentLabel.InnerTextAsync()).Trim();
                return string.IsNullOrWhiteSpace(parentLabelText) ? null : parentLabelText;
            }

            return null;
        }
        // ... to create and classify field observations 
        private async Task<FormFieldObservation> CreateFieldObservationAsync(
            Guid scanId,
            ILocator field,
            IPage page,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fieldObservation = new FormFieldObservation
            {
                ScanId = scanId,
                FieldName = await field.GetAttributeAsync("name"),
                HtmlId = await field.GetAttributeAsync("id"),
                FieldType = await GetFieldTypeAsync(field),
                Autocomplete = await field.GetAttributeAsync("autocomplete"),
                Placeholder = await field.GetAttributeAsync("placeholder"),
                Label = await GetFieldLabelAsync(field, page),
                IsRequired = await field.GetAttributeAsync("required") is not null
            };

            var category = _classifier.Classify(fieldObservation);

            return new FormFieldObservation
            {
                ScanId = scanId,
                FieldName = fieldObservation.FieldName,
                HtmlId = fieldObservation.HtmlId,
                FieldType = fieldObservation.FieldType,
                Autocomplete = fieldObservation.Autocomplete,
                Placeholder = fieldObservation.Placeholder,
                Label = fieldObservation.Label,
                IsRequired = fieldObservation.IsRequired,
                Category = category
            };
        }
    }
}
