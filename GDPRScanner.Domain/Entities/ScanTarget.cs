using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Domain.Entities
{
    // Object representing a target for scanning
    public class ScanTarget
    {
        public string Url { get; init; } = string.Empty;
    }
}
