using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Shared.Requests
{
    // Request model for initiating a scan
    public class ScanRequest
    {
        public string Url { get; set; } = string.Empty;
    }
}
