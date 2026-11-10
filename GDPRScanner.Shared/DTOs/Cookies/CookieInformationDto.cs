namespace GDPRScanner.Shared.DTOs.Cookies;

public sealed class CookieInformationDto
{
    public required string DetectionStatus { get; init; }
    public required string SourcePageUrl { get; init; }
    public string? InformationUrl { get; init; }
    public string? MatchedLinkText { get; init; }
}
