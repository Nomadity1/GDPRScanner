
namespace GDPRScanner.Shared.Enums
{
    // Categories for the status of a scan 
    public enum ScanStatus
    {
        Queued,
        Running,
        Completed,
        Failed,
        // Append new values so existing numeric status values remain unchanged.
        Cancelling,
        Cancelled
    }
}
