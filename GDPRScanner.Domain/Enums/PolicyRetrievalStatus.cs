using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Domain.Enums
{
    // Enum to represent the status of whether a policy retrieval attempt was made and its outcome
    public enum PolicyRetrievalStatus
    {
        NotAttempted,
        Succeeded,
        Failed
    }
}
