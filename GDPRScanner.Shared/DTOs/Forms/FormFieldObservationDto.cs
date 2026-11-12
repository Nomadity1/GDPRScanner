using GDPRScanner.Shared.DTOs.Forms;

namespace GDPRScanner.Shared.DTOs.Forms
{

    // Represents an observation of a form field on a scanned page
    public sealed class FormFieldObservationDto
    {
        public Guid Id { get; init; }
        public string? FieldName { get; init; }
        public string? HtmlId { get; init; } 
        public string? Type { get; init; } 
        public string? Autocomplete { get; init; }
        public string? Placeholder { get; init; }
        public string? Label { get; init; }
        public string? Category { get; init; } = "Unknown"; // Default value 
    }
}
