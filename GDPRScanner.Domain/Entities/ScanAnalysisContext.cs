using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Domain.Entities;

// Class describing the state and content of the current scan 
public class ScanAnalysisContext
{
    public Guid ScanId { get; init; }

    public ScanTarget Target { get; init; } = null!;

    public ScanStatus Status { get; set; }

    // To be further developed 
    // What is the scan working with? What did it find?
    // Observations, Classifications, Evidence, Findings 
}