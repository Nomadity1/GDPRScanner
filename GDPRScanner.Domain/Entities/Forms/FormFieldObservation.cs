using GDPRScanner.Domain.Enums.Forms;

namespace GDPRScanner.Domain.Entities.Forms
{
    // Class describes what was observed during a scan regarding a FORM FIELD on a website
    public sealed class FormFieldObservation
    {
        // Unique identifier for form field observation 
        public Guid FormFieldId { get; init; } = Guid.NewGuid();
        // Scan id 
        public Guid ScanId { get; init; }
        
        // Technical HTML attributes
        public string? FieldName { get; init; } // Nullables if not found 
        public string? Type { get; init; } 
        public string? Autocomplete { get; init; }
        public string? Placeholder { get; init; }
        public string? Label { get; init; }
        public bool IsRequired { get; init; }
        public string? SourcePageUrl { get; init; } // The page on which the field was found

        // Category of the form field
        public FormFieldCategory Category { get; init; } = FormFieldCategory.Unknown;
    }
}
