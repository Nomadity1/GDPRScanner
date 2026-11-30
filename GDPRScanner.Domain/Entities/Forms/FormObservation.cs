using GDPRScanner.Domain.Entities.PrivacyPolicies;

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
        
        // HTML form attributes
        public string? Action { get; set; }
        public string? Method { get; set; }

        // Identifies synthetic observations containing fields outside form elements.
        public bool IsStandalone { get; set; }
        public bool IsEmbedded { get; set; }
        public string? FrameUrl { get; set; }
        public string? FrameKey { get; set; }

        public FormIdentification? Identification { get; set; }
        public string? PageLanguage { get; set; }
        public string? LanguageFallbackFrom { get; set; }

        // List of identified form fields
        public List<FormFieldObservation> FieldObservations { get; init; }
            = [];

        // Privacy information associated with the form
        public bool PrivacyLinkFound { get; set; }

        public bool PrivacyTextFound { get; set; }

        public bool AssociationIsUnclear { get; set; }

        public bool PrivacyInformationCheckCompleted { get; set; }

        // A short DOM excerpt; this is an observation, not a policy content assessment.
        public string? PrivacyInformationExcerpt { get; set; }

        // Privacy information associated with the form
        public PrivacyPolicyObservation? PrivacyInformation { get; set; }
    }
}
