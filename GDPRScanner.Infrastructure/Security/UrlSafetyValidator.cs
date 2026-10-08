using System.Net;
using System.Net.Sockets;

namespace GDPRScanner.Infrastructure.Security;

// Helper class to ensure that URLs are safe to access,
//      preventing SSRF attacks by validating the scheme
//      and host of the provided URI
public static class UrlSafetyValidator
{
    // Method to check if the URL scheme is allowed 
    public static async Task<bool> IsAllowedAsync(
        string url)
    {
        if (!Uri.TryCreate(
            url,
            UriKind.Absolute,
            out var uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttp &&
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        return await IsHostAllowedAsync(uri.Host);
    }

    // Method to check if the host is allowed by resolving its IP addresses
    private static async Task<bool> IsHostAllowedAsync(
        string host)
    {
        if (IsLocalHostName(host))
            return false;

        IPAddress[] addresses;

        try
        {
            addresses =
                await Dns.GetHostAddressesAsync(host);
        }
        catch
        {
            return false;
        }

        if (addresses.Length == 0)
            return false;

        return addresses.All(IsPublicAddress);
    }

    // Method to check if the host is a local hostname (localhost or localhost.localdomain)
    private static bool IsLocalHostName(string host)
    {
        return host.Equals(
                   "localhost",
                   StringComparison.OrdinalIgnoreCase)
               ||
               host.Equals(
                   "localhost.localdomain",
                   StringComparison.OrdinalIgnoreCase);
    }

    // Method to check if the IP address is public
    private static bool IsPublicAddress(
        IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
            return false;

        if (address.Equals(IPAddress.Any) ||
            address.Equals(IPAddress.IPv6Any))
        {
            return false;
        }

        if (address.AddressFamily ==
            AddressFamily.InterNetwork)
        {
            return IsPublicIPv4(address);
        }

        if (address.AddressFamily ==
            AddressFamily.InterNetworkV6)
        {
            return IsPublicIPv6(address);
        }

        return false;
    }

    // Method to check if the IPv4 address is public
    private static bool IsPublicIPv4(
        IPAddress address)
    {
        var bytes = address.GetAddressBytes();

        int first = bytes[0];
        int second = bytes[1];

        // 10.0.0.0/8
        if (first == 10)
            return false;

        // 172.16.0.0/12
        if (first == 172 &&
            second >= 16 &&
            second <= 31)
            return false;

        // 192.168.0.0/16
        if (first == 192 &&
            second == 168)
            return false;

        // 127.0.0.0/8
        if (first == 127)
            return false;

        // 169.254.0.0/16
        if (first == 169 &&
            second == 254)
            return false;

        // 100.64.0.0/10
        if (first == 100 &&
            second >= 64 &&
            second <= 127)
            return false;

        // 0.0.0.0/8
        if (first == 0)
            return false;

        // 224.0.0.0/4 – multicast
        if (first >= 224)
            return false;

        return true;
    }

    // Method to check if the IPv6 address is public
    private static bool IsPublicIPv6(
        IPAddress address)
    {
        var bytes = address.GetAddressBytes();

        // ::1
        if (IPAddress.IsLoopback(address))
            return false;

        // fc00::/7 – unique local addresses
        if ((bytes[0] & 0xFE) == 0xFC)
            return false;

        // fe80::/10 – link local
        if (bytes[0] == 0xFE &&
            (bytes[1] & 0xC0) == 0x80)
            return false;

        // ff00::/8 – multicast
        if (bytes[0] == 0xFF)
            return false;

        return true;
    }
}
