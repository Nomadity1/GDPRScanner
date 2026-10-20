using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Models;

namespace GDPRScanner.Application.Services;

public class PrivacyPolicyResultService(
    IScanStateStore scans, IPrivacyPolicyStore policies)
{
    public PrivacyPolicyScanResult? Get(Guid scanId)
    {
        var scan = scans.Get(scanId);
        // Missing content must not be confused with an unknown scan.
        return scan is null ? null : new PrivacyPolicyScanResult(scan, policies.Get(scanId));
    }
}
