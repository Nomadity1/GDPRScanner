using GDPRScanner.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Shared.Responses
{
    public class ScanResponse
    {
        public Guid ScanId { get; set; } 
        public ScanStatus Status { get; set; }
    }
}
