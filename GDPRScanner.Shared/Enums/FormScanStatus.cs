namespace GDPRScanner.Shared.Enums;

// A completed overall scan can still contain an unfinished form check.
public enum FormScanStatus
{
    Completed,
    TimedOut,
    Failed,
    NotAttempted
}
