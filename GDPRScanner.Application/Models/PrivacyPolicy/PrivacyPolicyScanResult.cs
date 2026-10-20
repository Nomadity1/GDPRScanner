using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;

namespace GDPRScanner.Application.Models.PrivacyPolicy;

// Combines scan metadata with the policy result, when available.
public record PrivacyPolicyScanResult(ScanState Scan, PrivacyPolicyResult? Policy);
