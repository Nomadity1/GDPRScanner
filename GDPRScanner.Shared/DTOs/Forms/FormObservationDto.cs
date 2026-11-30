using System.Text.Json.Serialization;

namespace GDPRScanner.Shared.DTOs.Forms
{
    public sealed class FormObservation
    {
        public Guid FormId { get; init; }
        public string PageUrl { get; init; } = string.Empty;
        public string? Action { get; init; }
        public string? Method { get; init; }
        public bool IsStandalone { get; init; }
        public bool IsEmbedded { get; init; }
        public string? FrameUrl { get; init; }
        public FormIdentificationDto? Identification { get; init; }
        public string? PageLanguage { get; init; }
        public string? LanguageFallbackFrom { get; init; }

        public bool PrivacyInformationCheckCompleted { get; init; }
        public bool PrivacyLinkFound { get; init; }
        public bool PrivacyTextFound { get; init; }
        public bool AssociationIsUnclear { get; init; }
        public string? PrivacyInformationUrl { get; init; }
        public string? PrivacyInformationExcerpt { get; init; }

        // Canonical property used by the frontend.
        public IReadOnlyList<FormFieldObservationDto> FieldObservations { get; init; } = [];

        // Backward-compatibility alias for clients still reading the old name.
        [JsonPropertyName("fieldObservationList")]
        public IReadOnlyList<FormFieldObservationDto> FieldObservationList => FieldObservations;
    }
}
