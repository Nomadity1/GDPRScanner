using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Application.Abstractions.Scanning;

// A reporter belongs to one worker dependency-injection scope, including policy retrieval.
public interface IScanProgressReporter
{
    // Keep the original scan ID even when a component operates on a policy observation ID.
    void Initialize(Guid scanId);
    Task ReportAsync(ScanPhase phase, CancellationToken cancellationToken = default);
}
