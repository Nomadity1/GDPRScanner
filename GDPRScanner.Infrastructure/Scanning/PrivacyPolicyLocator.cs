using GDPRScanner.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Infrastructure.Scanning
{
    public interface IPrivacyPolicyLocator
    {
        public class PrivacyPolicyLinkCandidate // Class can be moved to 
        {
            public string Href { get; init; } = string.Empty;

            public string LinkText { get; init; } = string.Empty;
        }
        PrivacyPolicyObservation Locate(
            Guid scanId,
            string sourcePageUrl,
            IReadOnlyCollection<PrivacyPolicyLinkCandidate> candidates);
    }
}
