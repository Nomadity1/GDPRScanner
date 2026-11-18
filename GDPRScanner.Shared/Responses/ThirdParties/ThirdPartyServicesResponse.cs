using GDPRScanner.Shared.DTOs.ThirdParties;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses.ThirdParties;

public sealed class ThirdPartyServicesResponse
{
    public Guid ScanId { get; init; }
    public string ScannedUrl { get; init; } = string.Empty;
    public ScanStatus Status { get; init; }
    public string? ErrorMessage { get; init; }

    // Count hostnames/services once across all consent scenarios, not once per row.
    // Null means no result is saved; zero is a saved empty summary.
    public int? ThirdPartyDomainCount { get; init; }
    public int? KnownServiceCount { get; init; }
    public IReadOnlyCollection<ThirdPartyServiceDto>? Observations { get; init; }
    public IReadOnlyCollection<ThirdPartyPolicyReferenceDto> PolicyReferences { get; init; } = [];
}

public sealed record ThirdPartyPolicyReferenceDto(
    string ServiceName, string Status, string? Excerpt, string? SourceUrl);
