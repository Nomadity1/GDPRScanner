using GDPRScanner.Domain.Entities.PrivacyPolicies;
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Application.Models.PrivacyPolicy
{
    // Class of a model to represent a candidate link for a privacy policy
    // Class can later be moved to it own file 
    public class PrivacyPolicyLinkCandidate
    {
        public string Href { get; init; } = string.Empty;

        public string LinkText { get; init; } = string.Empty;
    }
}
