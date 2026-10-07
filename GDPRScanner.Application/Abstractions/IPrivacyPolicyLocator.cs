using GDPRScanner.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Application.Abstractions
{
    public interface IPrivacyPolicyLocator
    {
        // Method that utilises the PrivacyPolicyObservation entity
        //      to locate the privacy policy based on the provided
        //      scan ID, source page URL, and HTML content
        PrivacyPolicyObservation Locate(
            Guid scanId,
            string sourcePageUrl,
            string html);
    }
}
