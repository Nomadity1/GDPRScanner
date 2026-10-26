namespace GDPRScanner.Infrastructure.Diagnostics;

// The worker must not take another job while previous browser work may still run.
// Carries cleanup failures separately from ordinary page errors; inner keeps the original exception.
internal sealed class ScanCleanupException(string message, Exception? inner = null)
    : Exception(message, inner);