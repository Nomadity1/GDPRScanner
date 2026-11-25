namespace GDPRScanner.Infrastructure.Workers;

public sealed class ScanWorkerOptions
{
    public const string SectionName = "Scanning";

    // One deadline covers website scanning, consent scenarios and policy analysis.
    public int TimeoutSeconds { get; set; } = 180;

    // Form crawling must leave time for consent scenarios and policy retrieval.
    public int FormTimeoutSeconds { get; set; } = 30;
}
