namespace GDPRScanner.Application.Models.Consent;

/// <summary>
/// Keeps one scan's Reject outcome, captured observations and optional comparison together.
/// A null comparison means no completed Reject measurement was available to compare.
/// </summary>
public sealed class RejectAnalysisResult
{
    public Guid ScanId { get; init; }
    public required RejectScanResult Scenario { get; init; }
    public RejectComparisonResult? Comparison { get; init; }
}
