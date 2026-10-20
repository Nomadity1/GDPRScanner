using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Models.PrivacyPolicy;

namespace GDPRScanner.Application.Abstractions.PrivacyPolicy
{
    public interface IPrivacyPolicyLocator
    {
        // Method that utilises the PrivacyPolicyObservation entity
        //      to locate the privacy policy based on the provided
        //      scan ID, source page URL, and HTML content
        PrivacyPolicyObservation Locate(
            Guid scanId,
            string sourcePageUrl,
            IReadOnlyCollection<PrivacyPolicyLinkCandidate> candidates);
    }
}
