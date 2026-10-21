namespace GDPRScanner.Application.Models.Consent
{
    // Keeps one scan's Accept outcome, captured observations and optional comparison together
    // A null comparison means no completed Accept measurement was available to compare
    public sealed class AcceptAnalysisResult
    {
        public Guid ScanId { get; init; }
        public required AcceptScanResult Scenario { get; init; }
        public AcceptComparisonResult? Comparison { get; init; }
    }

}
