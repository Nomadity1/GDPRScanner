using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Enums.Forms;
using GDPRScanner.Application.Abstractions.Forms;

namespace GDPRScanner.Application.Services.Forms
{
    // Service class that implements the IFormFieldClassifier interface
    // based on observations made during a scan it classifies form fields
    // that indicate possible collection of personal information
    public class FormFieldClassifier : IFormFieldClassifier
    {
        // Method to classify a form field observation and return the classification result
        // A later version could include confidence scoring of the classification
        public FormFieldCategory Classify(FormFieldObservation field)
        {
            // Check and throw an exception if the field is null
            ArgumentNullException.ThrowIfNull(field);

            // Normalize the field properties to lower case and trim whitespace for consistent comparison
            var type = Normalize(field.FieldType);
            var autocomplete = Normalize(field.Autocomplete);
            var name = Normalize(field.FieldName);
            var htmlId = Normalize(field.HtmlId);
            var placeholder = Normalize(field.Placeholder);
            var label = Normalize(field.Label);

            // Local variable to represent all information for the observation
            var metadata = $"{name} {htmlId} {placeholder} {label}";

            // FIELD TYPES
            // E-mail 
            if (type == "email" ||
                ContainsAny(autocomplete, "email") ||
                ContainsAny(metadata, "email", "e-mail", "epost", "e-post"))
            {
                return FormFieldCategory.Email;
            }

            // Phone
            if (type == "tel" ||
                ContainsAny(autocomplete, "tel", "tel-national", "tel-country-code") ||
                ContainsAny(metadata, "phone", "telephone", "mobile",
                    "telefon", "mobil"))
            {
                return FormFieldCategory.Phone;
            }

            // Address
            if (ContainsAny(autocomplete,
                    "street-address", "address-line1", "address-line2",
                    "postal-code", "address-level1", "address-level2") ||
                ContainsAny(metadata,
                    "address", "street", "postal", "postcode",
                    "zip", "city", "adress", "gata", "postnummer",
                    "postort", "ort"))
            {
                return FormFieldCategory.Address;
            }

            // Name
            if (ContainsAny(autocomplete,
                    "name", "given-name", "family-name",
                    "additional-name", "honorific-prefix") ||
                ContainsAny(metadata,
                    "name", "firstname", "first-name",
                    "lastname", "last-name", "fullname",
                    "full-name", "fornamn", "förnamn", 
                    "efternamn", "namn"))
            {
                return FormFieldCategory.Name;
            }

            // Free text
            if (type == "textarea")
            {
                return FormFieldCategory.FreeText;
            }

            return FormFieldCategory.Unknown;
        }

        // Helper method
        private static string Normalize(string? value)
        {
            return value?.Trim().ToLowerInvariant() ?? string.Empty;
        }

        // Helper method
        private static bool ContainsAny(string source, params string[] terms)
        {
            return terms.Any(term =>
                source.Contains(term, StringComparison.OrdinalIgnoreCase));
        }
    }
}
