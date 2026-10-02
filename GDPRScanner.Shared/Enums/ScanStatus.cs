using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Domain.Enums
{
    // Categories for the status of a scan 
    public enum ScanStatus
    {
        Queued,
        Running,
        Completed,
        Failed
    }
}
