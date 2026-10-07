using GDPRScanner.Domain.Entities;

namespace GDPRScanner.Application.Abstractions;

// Stores retrieved policy content for each scan.
public interface IPrivacyPolicyStore
{
    // Save or replace the policy content belonging to a scan.
    void Save(Guid scanId, PrivacyPolicy policy);

    // Return the stored content, or null if none has been saved.
    PrivacyPolicy? Get(Guid scanId);
}