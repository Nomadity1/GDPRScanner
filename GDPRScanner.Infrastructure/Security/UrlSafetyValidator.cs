using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Infrastructure.Security
{
    // Helper class to ensure that URLs are safe to access,
    //      preventing SSRF attacks by validating the scheme
    //      and host of the provided URI
    public static class UrlSafetyValidator
    {
        // NOTE that this is not a complete SSRF protection 
        // Needs to be developed for Playwright requests and navigation events
        public static bool IsAllowed(string url)
        {
            // Try create a valid absolute URI from the provided URL string
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return false;
            }

            // Only HTTPS and HTTP are allowed
            if (uri.Scheme != Uri.UriSchemeHttp &&
                uri.Scheme != Uri.UriSchemeHttps)
            {
                return false;
            }

            // Block local and private destinations
            if (IsPrivateOrLocalHost(uri.Host))
            {
                return false;
            }

            return true;
        }

        private static bool IsPrivateOrLocalHost(string host)
        {
            // Check for localhost and loopback addresses
            if (host.Equals(
                    "localhost",
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Check for IPv4 loopback address
            if (host.Equals(
                    "127.0.0.1",
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Check for IPv6 loopback address
            if (host.Equals(
                    "::1",
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }
    }
}
