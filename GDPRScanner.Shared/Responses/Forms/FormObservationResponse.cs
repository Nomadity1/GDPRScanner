

using GDPRScanner.Shared.DTOs.Forms;

namespace GDPRScanner.Shared.Responses.Forms
{
    public sealed class FormObservationResponse
    {
        public Guid ScanId { get; init; }

        // N.B. The list of forms includes list of fields of each form
        public IReadOnlyList<FormObservationDto> Observations
        { get; init; } = Array.Empty<FormObservationDto>(); 
    }
}
