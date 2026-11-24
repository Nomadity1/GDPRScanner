namespace GDPRScanner.Application.Services.Cookies;

public sealed record CookiePurposeAssessment(
    string Purpose, string Kind, string Label, string Reason, CookieCatalogHint? CatalogHint = null,
    string? SourceUrl = null, string? ConsentCategory = null, string? ReasonCode = null);

public sealed record CookieCatalogHint(string Service, string Category, bool DomainMatched, string SourceUrl);
