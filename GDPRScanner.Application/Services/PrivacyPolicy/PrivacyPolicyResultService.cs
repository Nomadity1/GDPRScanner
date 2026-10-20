using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;

namespace GDPRScanner.Application.Services.PrivacyPolicy;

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
