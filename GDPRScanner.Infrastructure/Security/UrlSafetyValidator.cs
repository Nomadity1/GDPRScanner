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
        public static bool IsAllowed(Uri uri)
        {
            if (uri.Scheme != Uri.UriSchemeHttp &&
                uri.Scheme != Uri.UriSchemeHttps)
            {
                return false;
            }

            if (IsPrivateOrLocalHost(uri.Host))
            {
                return false;
            }

            return true;
        }

        private static bool IsPrivateOrLocalHost(string host)
        {
            if (host.Equals(
                    "localhost",
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (host.Equals(
                    "127.0.0.1",
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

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
