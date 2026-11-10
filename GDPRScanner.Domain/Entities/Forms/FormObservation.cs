using GDPRScanner.Domain.Enums.Forms;

namespace GDPRScanner.Domain.Entities.Forms
{
    // Class describes what was observed during a scan regarding FORM DETECTION on a website
    public sealed class FormObservation
    {
        public Guid Id { get; init; } = Guid.NewGuid();
        public Guid ScanId { get; init; }
        public string SourcePageUrl { get; init; } = string.Empty;
        public DateTimeOffset ObservedAtUtc { get; init; }
            = DateTimeOffset.UtcNow;
        public FormType FormType { get; init; }
        public List<FormFieldObservation> FieldObservations { get; init; }
            = new List<FormFieldObservation>();
    }
}
