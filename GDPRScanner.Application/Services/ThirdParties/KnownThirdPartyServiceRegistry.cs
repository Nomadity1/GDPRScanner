using GDPRScanner.Application.Abstractions.ThirdParties;

using GDPRScanner.Domain.Entities.ThirdParties;

namespace GDPRScanner.Application.Services.ThirdParties;

/// <summary>
/// A small, explicit service registry. Lookups are local and do not contact providers.
/// Sources and the scope of each entry are documented in the accompanying README.
/// </summary>
public sealed class KnownThirdPartyServiceRegistry : IKnownThirdPartyServiceRegistry
{
    private static readonly KnownService[] Entries =
    [
        new("Google Analytics", "Analytics", ["google-analytics.com"]),
        new("YouTube", "Video", ["youtube.com", "youtube-nocookie.com"]),
        new("Vimeo", "Video", ["vimeo.com"])
    ];

    public KnownService? Find(string? hostname)
    {
        var normalized = ThirdPartyHostname.Normalize(hostname);
        if (normalized is null)
            return null;

        foreach (var service in Entries)
        {
            foreach (var domain in service.Domains)
            {
                var root = ThirdPartyHostname.Normalize(domain);
                // A dot boundary allows real subdomains, but not lookalikes such as
                // notyoutube.com or youtube.com.example.org. Do not use substring matching.
                if (root is not null && (normalized.Equals(root, StringComparison.Ordinal) ||
                    normalized.EndsWith("." + root, StringComparison.Ordinal)))
                    return service;
            }
        }

        // No match means unknown. Do not infer a service from a brand-like hostname.
        return null;
    }
}
