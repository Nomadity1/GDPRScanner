using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Application.Abstractions
{
    public interface IWebsiteScanner
    {
        // Asynchronous task to scan a website given its URL
        Task ScanAsync(string url, CancellationToken cancellationToken = default);
    }
}
