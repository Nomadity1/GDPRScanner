using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Enums.Forms;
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

        // Constructor to initialize the PlaywrightFormScanner with a form field classifier
        private static readonly HashSet<FormFieldCategory> PersonalDataCategories = 
            [
            FormFieldCategory.Name,
            FormFieldCategory.Email,
            FormFieldCategory.Phone,
            FormFieldCategory.Address,
            FormFieldCategory.FreeText
            ];
        // Tokens to identify cookie consent or related fields that are not relevant for personal data collection
        private static readonly string[] CookieConsentTokens =
            [
            "cookie", "cookies", "consent", "samtycke", "gdpr-consent", "cmp", "oneTrust", "cookiebot"
            ];
        // Constructor

        public PlaywrightFormScanner(IFormFieldClassifier classifier)
        {
            _classifier = classifier;
        }

        // Helper method to determine if a standalone field should be kept based on its category and metadata
        private static bool ShouldKeepStandaloneField(FormFieldObservation field)
        {
            // Keep standalone fields that are classified as collecting personal information
            if (PersonalDataCategories.Contains(field.Category))
                return true;

            var type = (field.FieldType ?? string.Empty).Trim().ToLowerInvariant();

            // Skip fields that are of types that are not relevant for personal data collection
            if (type is "checkbox" or "radio" or "button" or "submit" or "reset" or "hidden")
                return false;

            var metadata = string.Join(" ",
                field.FieldName, field.HtmlId, field.Label, field.Placeholder, field.Autocomplete);

            // Skip fields that contain cookie consent or related tokens in their metadata
            if (CookieConsentTokens.Any(t =>
                    metadata.Contains(t, StringComparison.OrdinalIgnoreCase)))
                return false;

            // Unknown standalone without personal data signal is filtered out
            return false;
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
                var configuration = await FormDomMetadata.ReadConfigurationAsync(form, cancellationToken);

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
                        configuration,
                        cancellationToken);

                    // Add the field observation to the form observation
                    formObservation.FieldObservations.Add(fieldObservation);
                }
                await FormPrivacyInformationScanner.ObserveAsync(form, formObservation, cancellationToken);
                await FormIdentityScanner.ObserveAsync(form, formObservation, cancellationToken, configuration.Name);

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
                        null,
                        cancellationToken);

                    //detachedObservation.FieldObservations.Add(fieldObservation);
                    // Conditional to keep only standalone fields that are likely to collect personal information
                    if (ShouldKeepStandaloneField(fieldObservation))
                    {
                        detachedObservation.FieldObservations.Add(fieldObservation);
                    }
                }

                //formObservationList.Add(detachedObservation);
                // Save only when at least one standalone field looks relevant for personal data collection
                if (detachedObservation.FieldObservations.Count > 0)
                {
                    formObservationList.Add(detachedObservation);
                }
            }

            var formFrames = await ExternalFormServiceDiscovery.FramesAsync(page, pageUrl, cancellationToken);
            foreach (var target in formFrames.Where(target => target.Frame is not null).Take(ExternalFormServiceDiscovery.MaxReadableFrames))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var frame = target.Frame!;
                if (frame.IsDetached || frame.Url == "about:blank") continue;
                try
                {
                    await frame.WaitForLoadStateAsync(LoadState.DOMContentLoaded,
                        new FrameWaitForLoadStateOptions { Timeout = 750 }).WaitAsync(cancellationToken);
                    formObservationList.AddRange(await ScanEmbeddedFormAsync(scanId, frame, target.Key, pageUrl, cancellationToken));
                }
                catch (PlaywrightException) { cancellationToken.ThrowIfCancellationRequested(); }
                catch (TimeoutException) { cancellationToken.ThrowIfCancellationRequested(); }
            }
            return formObservationList;
        }

        private async Task<IReadOnlyList<FormObservation>> ScanEmbeddedFormAsync(
            Guid scanId, IFrame frame, string frameKey, string sourceUrl, CancellationToken cancellationToken)
        {
            var documentUrl = Uri.TryCreate(frame.Url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
                ? frame.Url : sourceUrl;
            var observations = new List<FormObservation>();
            var forms = frame.Locator("form");
            var formCount = Math.Min(await forms.CountAsync().WaitAsync(cancellationToken), 12);
            for (var i = 0; i < formCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Get the form at index i
                var form = forms.Nth(i);
                var configuration = await FormDomMetadata.ReadConfigurationAsync(form, cancellationToken);

                // Create an observation (FormObservation object)
                var formObservation = new FormObservation
                {
                    ScanId = scanId,
                    SourcePageUrl = sourceUrl,
                    IsEmbedded = true, FrameUrl = frame.Url, FrameKey = frameKey,
                    Action = await GetFormActionAsync(form, documentUrl),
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
                        configuration,
                        cancellationToken);

                    // Add the field observation to the form observation
                    formObservation.FieldObservations.Add(fieldObservation);
                }
                // Inspect privacy evidence within this frame; later booking steps remain outside the observation.
                await FormPrivacyInformationScanner.ObserveAsync(form, formObservation, cancellationToken);
                await FormIdentityScanner.ObserveAsync(form, formObservation, cancellationToken, configuration.Name, documentUrl);

                // Add the form observation to the list of form observations
                observations.Add(formObservation);
            }

            return observations;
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
        // ... to create and classify field observations 
        private async Task<FormFieldObservation> CreateFieldObservationAsync(
            Guid scanId,
            ILocator field,
            FormConfiguration? configuration,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var metadata = await FormDomMetadata.ReadFieldAsync(field, configuration, cancellationToken);
            var fieldObservation = new FormFieldObservation
            {
                ScanId = scanId,
                FieldName = metadata.FieldName,
                HtmlId = metadata.HtmlId,
                FieldType = metadata.FieldType,
                Autocomplete = metadata.Autocomplete,
                Placeholder = metadata.Placeholder,
                Label = metadata.Label,
                IsRequired = metadata.IsRequired,
                RequiredSource = metadata.RequiredSource,
                RequiredScope = metadata.RequiredScope,
                IsVisible = metadata.IsVisible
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
                RequiredSource = fieldObservation.RequiredSource,
                RequiredScope = fieldObservation.RequiredScope,
                IsVisible = fieldObservation.IsVisible,
                Category = category
            };
        }
    }
}
