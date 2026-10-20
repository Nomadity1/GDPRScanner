using GDPRScanner.Shared.DTOs.Consent;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Shared.Responses.Consent;

/// <summary>
/// Combines scan metadata with the saved Reject scenario.
/// Scan-level failures and Reject-attempt failures are reported separately.
/// </summary>
public sealed class RejectResultResponse
{
    public Guid ScanId { get; init; }
    public string ScannedUrl { get; init; } = string.Empty;
    public ScanStatus Status { get; init; }
    public string? ErrorMessage { get; init; }
    // null means no Reject result has been saved for this scan.
    public RejectScenarioDto? Reject { get; init; }
}
