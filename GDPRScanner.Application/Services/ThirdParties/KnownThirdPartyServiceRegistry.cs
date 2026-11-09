using GDPRScanner.Application.Abstractions.ThirdParties;
using GDPRScanner.Application.Models.ThirdParties;

namespace GDPRScanner.Application.Services.ThirdParties;

/// <summary>
/// A small, explicit service registry. Lookups are local and do not contact providers.
/// Sources and the scope of each entry are documented in the accompanying README.
/// </summary>
public sealed class KnownThirdPartyServiceRegistry : IKnownThirdPartyServiceRegistry
{
    private static readonly (string Domain, KnownThirdPartyService Service)[] Entries =
    [
        ("google-analytics.com", new("Google Analytics", "Analytics")),
        ("youtube.com", new("YouTube", "Video")),
        ("youtube-nocookie.com", new("YouTube", "Video")),
        ("vimeo.com", new("Vimeo", "Video"))
    ];

    public KnownThirdPartyService? Find(string? hostname)
    {
        var normalized = ThirdPartyHostname.Normalize(hostname);
        if (normalized is null)
            return null;

        foreach (var entry in Entries)
        {
            // A dot boundary allows real subdomains, but not lookalikes such as
            // notyoutube.com or youtube.com.example.org. Do not use substring matching.
            if (normalized.Equals(entry.Domain, StringComparison.Ordinal) ||
                normalized.EndsWith("." + entry.Domain, StringComparison.Ordinal))
                return entry.Service;
        }

        // No match means unknown. Do not infer a service from a brand-like hostname.
        return null;
    }
}
