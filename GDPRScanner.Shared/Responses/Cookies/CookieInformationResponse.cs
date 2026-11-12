using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses.Cookies;

public sealed class CookieInformationResponse
{
    public Guid ScanId { get; init; }
    public required string ScannedUrl { get; init; }
    public ScanStatus Status { get; init; }
    public CookieInformationDto? CookieInformation { get; init; }
}
