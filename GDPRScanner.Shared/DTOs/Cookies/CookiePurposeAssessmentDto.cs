namespace GDPRScanner.Shared.DTOs.Cookies;

public sealed record CookiePurposeAssessmentDto(
    string Purpose, string Kind, string Label, string Reason, CookieCatalogHintDto? CatalogHint = null,
    string? SourceUrl = null, string? ConsentCategory = null, string? ReasonCode = null);

public sealed record CookieCatalogHintDto(string Service, string Category, bool DomainMatched, string SourceUrl);
