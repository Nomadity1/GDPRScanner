

using GDPRScanner.Shared.DTOs.Forms;
using GDPRScanner.Shared.DTOs.Findings;

namespace GDPRScanner.Shared.Responses.Forms
{
    public sealed class FormObservationResponse
    {
        public Guid ScanId { get; init; }

        // N.B. The list of forms includes list of fields of each form
        public IReadOnlyList<FormObservationDto> Observations
        { get; init; } = [];

        public IReadOnlyList<FindingDto> Findings { get; init; } = [];
    }
}
