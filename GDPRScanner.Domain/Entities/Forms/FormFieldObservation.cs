using GDPRScanner.Domain.Enums.Forms;

namespace GDPRScanner.Domain.Entities.Forms
{
    // Class describes what was observed during a scan regarding a FORM FIELD on a website
    public sealed class FormFieldObservation
    {
        // Scan identification and observation data 
        public Guid Id { get; init; }
        public Guid FormObservationId { get; init; }
        public string? FieldName { get; init; } // Nullable if not found 
        public FormFieldCategory Category { get; set; } = FormFieldCategory.Unknown;
        public bool IsRequired { get; init; }

        // Technical metadata for form fields
        public string? Type { get; init; }
        public string? Autocomplete { get; init; }
        public string? Placeholder { get; init; }
        public string? Label { get; init; }
    }
}
