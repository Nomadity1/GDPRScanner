using System.Text.RegularExpressions;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Infrastructure.Scanning.Forms;

internal sealed record RegisteredExternalFormService(
    string Name, string[] Hosts, ExternalFormPurpose Purpose, string DestinationPattern,
    bool RequireDestinationEvidence = false)
{
    internal bool IsDestination(Uri uri) => Regex.IsMatch(Uri.UnescapeDataString(uri.AbsolutePath),
        DestinationPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}

// Consumer destinations only. Corporate, help and partner sites are not booking/ordering evidence.
internal static class ExternalFormServiceRegistry
{
    private static readonly RegisteredExternalFormService[] Services =
    [
        new("Bokadirekt", ["bokadirekt.se", "www.bokadirekt.se"], ExternalFormPurpose.Booking,
            @"^/places/[^/]+"),
        new("BokaBord", ["bokabord.se", "www.bokabord.se", "app.bokabord.se"], ExternalFormPurpose.Booking,
            @"/(?:reservation|restaurang)(?:/|$)"),
        new("TheFork", ["module.lafourchette.com"], ExternalFormPurpose.Booking,
            @"^/[a-z]{2}_[a-z]{2}/module/[a-z0-9]+(?:-[a-z0-9]+)*/?$", RequireDestinationEvidence: true),
        new("Foodora", ["foodora.se", "www.foodora.se"], ExternalFormPurpose.Ordering,
            @"^/(?:[a-z]{2}/)?restaurant/[^/]+"),
        new("Wolt", ["wolt.com", "www.wolt.com"], ExternalFormPurpose.Ordering,
            @"^/(?:[a-z]{2}(?:-[a-z]{2})?/)?[a-z]{3}/[^/]+/restaurant/[^/]+")
    ];

    internal static RegisteredExternalFormService? Find(Uri? uri) => uri is null ? null
        : Services.FirstOrDefault(service => service.Hosts.Contains(uri.IdnHost.TrimEnd('.'), StringComparer.OrdinalIgnoreCase));
}
