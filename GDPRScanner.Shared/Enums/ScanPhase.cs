namespace GDPRScanner.Shared.Enums;

// Describe actual work in progress; these are not percentages or a promise that a step will succeed.
public enum ScanPhase
{
    StartingBrowser,
    Baseline,
    ConsentDetection,
    PolicyLinkDetection,
    Reject,
    Accept,
    StartingPolicyBrowser,
    RetrievingPolicy,
    AnalysingPolicy,
    ClosingBrowser,
    SavingResults,
    ScanningForms
}
