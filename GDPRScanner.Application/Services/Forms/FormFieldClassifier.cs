using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Enums.Forms;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Models.Forms;

namespace GDPRScanner.Application.Services.Forms
{
    // Service class that implements the IFormFieldClassifier interface
    // to classify form fields based on observations made during a scan
    public class FormFieldClassifier : IFormFieldClassifier
    {
        // Method to classify a form field observation and return the classification result
        // A later version could include confidence of the classification
        public FormFieldClassificationResult Classify(FormFieldObservation field)
        {
            ArgumentNullException.ThrowIfNull(field);

            // Initialize tracking
            var matchedCategory = FormFieldCategory.Unknown;
            void AddMatch(FormFieldCategory category)
            {
                if (matchedCategory == FormFieldCategory.Unknown)
                    matchedCategory = category;
            }

            // Normalise field metadata
            var name = Normalise(field.FieldName);
            var id = Normalise(field.Id.ToString());
            var type = Normalise(field.Type);
            var autocomplete = Normalise(field.Autocomplete);
            var placeholder = Normalise(field.Placeholder);
            var label = Normalise(field.Label);

            var metadata = string.Join(" ",
                name, id, placeholder, label);

            // EMAIL
            if (type == "email")
                AddMatch(FormFieldCategory.Email);

            if (autocomplete == "email")
                AddMatch(FormFieldCategory.Email);

            if (ContainsAny(metadata,
                "email", "e-mail", "mailaddress",
                "epost", "e-post", "epostadress"))
                AddMatch(FormFieldCategory.Email);

            // PHONE
            if (type == "tel")
                AddMatch(FormFieldCategory.Phone);

            if (autocomplete == "tel" ||
                autocomplete == "tel-national" ||
                autocomplete == "tel-country-code")
                AddMatch(FormFieldCategory.Phone);

            if (ContainsAny(metadata,
                "phone", "telephone", "mobile",
                "cellphone", "phonenumber",
                "telefon", "mobil", "mobiltelefon",
                "telefonnummer", "mobiltelefonnummer", 
                "mobilnummer"))
                AddMatch(FormFieldCategory.Phone);

            // NAME
            if (autocomplete == "name" ||
                autocomplete == "given-name" ||
                autocomplete == "family-name" ||
                autocomplete == "namn" ||
                autocomplete == "förnamn" ||
                autocomplete == "efternamn")
                AddMatch(FormFieldCategory.Name);

            if (ContainsAny(metadata,
                "firstname", "first-name",
                "lastname", "last-name",
                "fullname", "full-name",
                "yourname", "customername", 
                "födelsenamn", "födelse-namn",
                "efternamn", "efter-namn",
                "fullständigt namn", "för-namn",
                "dittnamn", "ditt namn"))
                AddMatch(FormFieldCategory.Name);

            // ADDRESS
            if (autocomplete == "street-address" ||
                autocomplete == "address-line1" ||
                autocomplete == "address-line2" ||
                autocomplete == "adress" ||
                autocomplete == "adress-1" ||
                autocomplete == "adress-2" ||
                autocomplete == "c/o")
                AddMatch(FormFieldCategory.Address);

            if (ContainsAny(metadata,
                "address", "street", "postalcode",
                "postal-code", "zipcode", "zip-code", 
                "gatuadress", "postadress", "c/o",
                "leveransadress", "postnummer", "postort"))
                AddMatch(FormFieldCategory.Address);

            // FREE TEXT
            if (type == "textarea")
                AddMatch(FormFieldCategory.FreeText);

            if (ContainsAny(metadata,
                "message", "comment", "description",
                "feedback", "additionalinformation"))
                AddMatch(FormFieldCategory.FreeText);

            return new FormFieldClassificationResult { Category = matchedCategory };
        }

        private static string Normalise(string? value)
        {
            return (value ?? string.Empty)
                .Trim()
                .ToLowerInvariant()
                .Replace("_", "")
                .Replace("-", "")
                .Replace(" ", "");
        }

        private static bool ContainsAny(
            string source,
            params string[] terms)
        {
            return terms.Any(source.Contains);
        }
    }
}