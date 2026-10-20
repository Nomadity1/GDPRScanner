using GDPRScanner.Shared.DTOs.PrivacyPolicy;
using GDPRScanner.Shared.DTOs.Findings;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses.PrivacyPolicy;

// Returns scan metadata and the policy result when available.
public class PrivacyPolicyResultResponse
{
    public Guid ScanId { get; init; }

    public string ScannedUrl { get; init; } = string.Empty;

    public ScanStatus Status { get; init; }

    // Null when the policy result is not yet available.
    public PrivacyPolicyDto? Policy { get; init; }

    // Describes a scan-level failure, if one occurred.
    public string? ErrorMessage { get; init; }

    // Findings produced by the scan.
    // An empty collection means that no findings are included in this response.
    public IReadOnlyCollection<FindingDto> Findings { get; init; }
        = Array.Empty<FindingDto>();
}