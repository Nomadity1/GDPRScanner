using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Forms;

namespace GDPRScanner.Domain.Entities.Forms
{
    // Class describes what was observed during a scan regarding FORM DETECTION on a website
    public sealed class FormObservation
    {
        // Unique identifier for the form observation 
        public Guid FormId { get; init; } = Guid.NewGuid();
        // Scan id
        public Guid ScanId { get; init; }

        // URL of the page containing the form
        public string SourcePageUrl { get; init; } = string.Empty;
 
        // List of identified form fields
        public List<FormFieldObservation> FieldObservations { get; init; }
            = new List<FormFieldObservation>();

        // HTML form attributes
        public string? Action { get; set; }
        public string? Method { get; set; }

        // Privacy information associated with the form
        public PrivacyPolicyObservation? PrivacyInformation { get; set; }
       
        //// How closely privacy information is associated with the form
        //public string? PrivacyInformationContext { get; set; }
    }
}
