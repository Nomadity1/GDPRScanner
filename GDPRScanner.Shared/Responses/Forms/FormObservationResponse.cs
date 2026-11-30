

using GDPRScanner.Shared.DTOs.Forms;
using GDPRScanner.Shared.DTOs.Findings;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses.Forms
{
    public sealed class FormObservationResponse
    {
        public Guid ScanId { get; init; }
        public FormScanStatus? Status { get; init; }
        public IReadOnlyList<BookingObservationDto> BookingObservations { get; init; } = [];

        // N.B. The list of forms includes list of fields of each form
        public IReadOnlyList<FormObservation> Observations
        { get; init; } = [];

        public IReadOnlyList<FindingDto> Findings { get; init; } = [];
    }
}
