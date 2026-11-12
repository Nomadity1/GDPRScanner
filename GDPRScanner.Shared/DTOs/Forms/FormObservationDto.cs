

namespace GDPRScanner.Shared.DTOs.Forms
{
    public sealed class FormObservationDto
    {
        public Guid Id { get; init; }
        public string PageUrl { get; init; } = string.Empty;
        public string? ActionUrl { get; init; }
        public string? Method { get; init; }
        public IReadOnlyList<FormFieldObservationDto> FieldObservations
        { get; init; } = Array.Empty<FormFieldObservationDto>();
    }
}
