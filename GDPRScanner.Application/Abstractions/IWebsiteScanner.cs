using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Application.Abstractions
{
    public interface IWebsiteScanner
    {
        // Task to scan a website asynchronously given its URL 
        Task ScanAsync(string url);
    }
}
