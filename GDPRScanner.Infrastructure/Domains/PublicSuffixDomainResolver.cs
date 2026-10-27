using System.Globalization;
using System.Net;
using GDPRScanner.Application.Abstractions.Domains;
using Nager.PublicSuffix;
using Nager.PublicSuffix.Models;
using Nager.PublicSuffix.RuleParsers;
using Nager.PublicSuffix.RuleProviders;

namespace GDPRScanner.Infrastructure.Domains;

public sealed class PublicSuffixDomainResolver : IRegistrableDomainResolver
{
    // Parse the embedded list once. Runtime lookups never download rules or depend on writable Azure files.
    private static readonly Lazy<DomainParser> Parser = new(CreateParser);

    public string? GetRegistrableDomain(string? hostname)
    {
        var normalized = NormalizeHostname(hostname);
        if (normalized is null) return null;

        // Unknown suffixes and bare public suffixes do not provide a reliable registrable domain.
        return Parser.Value.TryParse(normalized, out var domain)
            && !string.IsNullOrEmpty(domain.RegistrableDomain)
                ? domain.RegistrableDomain.ToLowerInvariant()
                : null;
    }

    private static DomainParser CreateParser()
    {
        using var stream = typeof(PublicSuffixDomainResolver).Assembly.GetManifestResourceStream(
            "GDPRScanner.Infrastructure.Domains.public_suffix_list.dat")
            ?? throw new InvalidOperationException("The embedded Public Suffix List is missing.");
        using var reader = new StreamReader(stream);
        // Include private suffixes so different tenants, e.g. alice.github.io and bob.github.io, stay separate.
        var rules = new TldRuleParser(TldRuleDivisionFilter.All).ParseRules(reader.ReadToEnd());
        return new DomainParser(new StaticRuleProvider(rules));
    }

    // Normalize the hostname to a valid ASCII DNS name, or return null if it cannot be normalized.
    private static string? NormalizeHostname(string? hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname)) return null;
        var host = hostname.Trim();
        // Browser cookie domains may start with a dot; fully qualified DNS names may end with one.
        if (host.StartsWith('.')) host = host[1..];
        if (host.EndsWith('.')) host = host[..^1];
        if (host.Length == 0 || host.IndexOfAny(['/', '\\', ':', '?', '#', '@', '*', '%']) >= 0)
            return null;

        try
        {
            // Compare Unicode and punycode hostnames in the same ASCII representation.
            host = new IdnMapping { UseStd3AsciiRules = true }.GetAscii(host).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (host.Length > 253 || IPAddress.TryParse(host, out _)
            || Uri.CheckHostName(host) != UriHostNameType.Dns)
            return null;
        return host;
    }
}
