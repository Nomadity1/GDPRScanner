using AngleSharp;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Domain.Entities.Forms;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Forms
{

    // Scanner to identify forms and collect form metadata
    public sealed class FormScanner : IFormScanner
    {
        // DI of interface to classification service
        private readonly IFormFieldClassifier _classifier;

        public FormScanner(IFormFieldClassifier classifier)
        {
            _classifier = classifier;
        }

        // Implement IFormScanner interface to scan forms on a website and collect form metadata
        public Task<IReadOnlyList<FormObservation>> CreateFormObservation(Guid scanId, string url, string renderedHtml, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(url);
            ArgumentNullException.ThrowIfNull(renderedHtml); 
            cancellationToken.ThrowIfCancellationRequested();

            // Create local parser and document of the source page
            var parser = CreateParser();
            var document = parser.ParseDocument(renderedHtml);

            // List observations 
            var observations = new List<FormObservation>();

            // Search for the HTML form element
            var forms = document.QuerySelectorAll("form");

            // Search for HTML actions and methods 
            foreach (var form in forms)
            {
                cancellationToken.ThrowIfCancellationRequested();
                
                // Local variable for form observations
                var observation = new FormObservation
                {
                    ScanId = scanId,
                    SourcePageUrl = url,
                    Action = GetFormAction(form, new Uri(url)),
                    Method = GetFormMethod(form),
                    FieldObservations = []
                };

                var fields = form.QuerySelectorAll(
                    "input, textarea, select");

                foreach (var element in fields)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    // Local variable for fields in forms
                    var field = CreateFieldObservation(scanId, element, form, _classifier);
                    // Add to observation
                    observation.FieldObservations.Add(field);
                }
                // Add to list
                observations.Add(observation);
            }
            // Return the list of observations
            return Task.FromResult<IReadOnlyList<FormObservation>>(
                observations);
        }

        // Method to create Form Field Observations from the HTML elements
        // and classify them using the provided classifier
        private static FormFieldObservation CreateFieldObservation(
            Guid scanId,
            AngleSharp.Dom.IElement element,
            AngleSharp.Dom.IElement form,
            IFormFieldClassifier classifier)
        {
            var type = GetFieldType(element);

            var elementId = element.GetAttribute("id");
            var formFieldId = Guid.TryParse(elementId, out var parsedId)
                ? parsedId
                : Guid.NewGuid();

            var draft = new FormFieldObservation
            {
                ScanId = scanId,
                HtmlId = element.GetAttribute("id"),
                FieldName = element.GetAttribute("name"),
                FormFieldId = formFieldId,
                FieldType = type,
                Autocomplete = element.GetAttribute("autocomplete"),
                Placeholder = element.GetAttribute("placeholder"),
                Label = GetFieldLabel(element, form),
                IsRequired = element.HasAttribute("required")
            };

            return new FormFieldObservation
            {
                ScanId = draft.ScanId,
                FieldName = draft.FieldName,
                FormFieldId = draft.FormFieldId,
                FieldType = draft.FieldType,
                Autocomplete = draft.Autocomplete,
                Placeholder = draft.Placeholder,
                Label = draft.Label,
                IsRequired = draft.IsRequired,
                Category = classifier.Classify(draft)
            };
        }

        // ---------- HELPER METHODS ----------

        // Helper method to create a parser for the source page
        private static AngleSharp.Html.Parser.HtmlParser CreateParser()
        {
            return new AngleSharp.Html.Parser.HtmlParser();
        }

        // Helper method to assist the parser to find actions of forms
        private static string? GetFormAction(
            AngleSharp.Dom.IElement form,
            Uri pageUri)
        {
            var action = form.GetAttribute("action");

            if (string.IsNullOrWhiteSpace(action))
            {
                return pageUri.AbsoluteUri;
            }

            if (Uri.TryCreate(pageUri, action, out var actionUri))
            {
                return actionUri.AbsoluteUri;
            }

            return action;
        }

        // Helper method to assist the parser to find methods of forms

        private static string GetFormMethod(
            AngleSharp.Dom.IElement form)
        {
            var method = form.GetAttribute("method");

            return string.IsNullOrWhiteSpace(method)
                ? "GET"
                : method.Trim().ToUpperInvariant();
        }

        private static string GetFieldType(
            AngleSharp.Dom.IElement element)
        {
            var tagName = element.TagName.ToLowerInvariant();

            if (tagName == "textarea")
            {
                return "textarea";
            }

            if (tagName == "select")
            {
                return element.HasAttribute("multiple")
                    ? "select-multiple"
                    : "select-one";
            }

            // An input without an explicit type defaults to text
            var type = element.GetAttribute("type");

            return string.IsNullOrWhiteSpace(type)
                ? "text"
                : type.Trim().ToLowerInvariant();
        }

        private static string? GetFieldLabel(
            AngleSharp.Dom.IElement element,
            AngleSharp.Dom.IElement form)
        {
            var id = element.GetAttribute("id");

            // First, look for a label associated through its "for" attribute
            if (!string.IsNullOrWhiteSpace(id))
            {
                var matchingLabel = form
                    .QuerySelectorAll("label")
                    .FirstOrDefault(label =>
                        string.Equals(
                            label.GetAttribute("for"),
                            id,
                            StringComparison.Ordinal));

                if (matchingLabel is not null)
                {
                    return matchingLabel.TextContent.Trim();
                }
            }

            // Otherwise, check whether the field is inside a label element
            var parentLabel = element.Closest("label");

            return parentLabel?.TextContent.Trim();
        }
    }
}