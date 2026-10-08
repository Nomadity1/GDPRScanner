using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Models;

// Combines scan metadata with the policy result, when available.
public record PrivacyPolicyScanResult(ScanState Scan, PrivacyPolicyResult? Policy);
