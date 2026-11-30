using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.DTOs.Forms;

public sealed class BookingObservationDto
{
    public Guid Id { get; init; }
    public string SourcePageUrl { get; init; } = string.Empty;
    public IReadOnlyList<string> SourcePageUrls { get; init; } = [];
    public string Kind { get; init; } = "Link";
    public string? Label { get; init; }
    public string? ElementTag { get; init; }
    public string? ElementRole { get; init; }
    public string? TargetSource { get; init; }
    public string? TargetUrl { get; init; }
    public string? ProviderName { get; init; }
    public ExternalFormPurpose Purpose { get; init; } = ExternalFormPurpose.Unknown;
    public string? PurposeSource { get; init; }
    public bool IsExternal { get; init; }
    public string InspectionStatus { get; init; } = "LinkOnly";
    public IReadOnlyList<Guid> RelatedFormIds { get; init; } = [];
    public string? PageLanguage { get; init; }
    public string? LanguageFallbackFrom { get; init; }
}
