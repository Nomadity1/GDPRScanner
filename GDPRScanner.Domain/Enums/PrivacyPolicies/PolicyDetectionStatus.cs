using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Domain.Enums.PrivacyPolicies
{
    // Enum to represent the status of whether a policy was detected or not
    public enum PolicyDetectionStatus
    {
        Found,
        NotDetected,
        CouldNotCheck
    }
}
