using GDPRScanner.Domain.Entities.PrivacyPolicies;

namespace GDPRScanner.Application.Abstractions.PrivacyPolicy;

// Stores policy observations and optional content for each scan.
public interface IPrivacyPolicyStore
{
    // Save or replace the result using the observation's ScanId.
    void Save(PrivacyPolicyResult result);

    // Null means no result has been saved, not that no policy was detected.
    PrivacyPolicyResult? Get(Guid scanId);
}
