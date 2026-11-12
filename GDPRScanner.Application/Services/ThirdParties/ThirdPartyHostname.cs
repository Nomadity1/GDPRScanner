using System.Globalization;

namespace GDPRScanner.Application.Services.ThirdParties;

// Shared canonical hostname spelling for summaries and service lookups.
internal static class ThirdPartyHostname
{
    public static string? Normalize(string? domain)
    {
        // A cookie's leading dot and a hostname's trailing DNS dot do not identify
        // different hosts. IDN normalization also combines Unicode and punycode spellings.
        if (domain is null)
            return null;
        var hostname = domain.Trim().TrimStart('.').TrimEnd('.');
        if (hostname.Length == 0)
            return null;
        try
        {
            hostname = new IdnMapping().GetAscii(hostname).ToLowerInvariant();
            return Uri.CheckHostName(hostname) == UriHostNameType.Dns ? hostname : null;
        }
        catch (ArgumentException)
        {
            // Invalid hostnames cannot support a domain observation; never guess a replacement.
            return null;
        }
    }
}
