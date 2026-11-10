using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.Scanning;

namespace GDPRScanner.Application.Models.Consent;

// Model used to collect and pass the results of a consent scan to the analysis service
public sealed class ConsentAnalysisInput
{
    public required ScanAnalysisContext Context { get; init; }

    public string? BeforePageUrl { get; init; }
    public required IReadOnlyCollection<CookieObservation>BeforeCookies { get; init; }

    public required IReadOnlyCollection<NetworkRequestObservation>BeforeRequests { get; init; }

    public RejectScanResult? RejectResult { get; init; }

    public AcceptScanResult? AcceptResult { get; init; }

    public RejectComparisonResult? RejectComparison { get; init; }

    public AcceptComparisonResult? AcceptComparison { get; init; }
}