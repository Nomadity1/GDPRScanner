using System.Text.Json;
using System.Text.RegularExpressions;

namespace GDPRScanner.Application.Services.Cookies;

internal sealed class OpenCookieDatabase
{
    internal const string SourceUrl =
        "https://github.com/jkwakman/Open-Cookie-Database/tree/7786335566460016f07a50705a92fc781c976f6f";

    private const string ResourceName = "GDPRScanner.Application.OpenCookieDatabase.json";
    private readonly ILookup<string, Entry> _exactNames;
    private readonly Entry[] _patterns;

    internal static OpenCookieDatabase Snapshot { get; } = new();

    private OpenCookieDatabase()
    {
        using var stream = typeof(OpenCookieDatabase).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded resource {ResourceName}.");
        using var document = JsonDocument.Parse(stream);
        var entries = document.RootElement.EnumerateObject()
            .SelectMany(service => service.Value.EnumerateArray()
                .Select(row => CreateEntry(service.Name, row)))
            .OfType<Entry>()
            .ToArray();

        _exactNames = entries.Where(entry => !entry.Name.Contains('*'))
            .ToLookup(entry => entry.Name, StringComparer.Ordinal);
        _patterns = entries.Where(entry => entry.Pattern is not null).ToArray();
    }

    internal CookieCatalogHint? Find(string name, string cookieDomain)
    {
        var domain = NormalizeDomain(cookieDomain);
        var candidates = _exactNames[name]
            .Concat(_patterns.Where(entry => entry.Name != name && entry.Pattern!.IsMatch(name)))
            .Where(entry => entry.Domain is null || MatchesDomain(domain, entry.Domain))
            .ToArray();
        var corroborated = candidates.Where(entry => entry.Domain is not null).ToArray();
        if (corroborated.Length > 0)
            candidates = corroborated;

        var exact = candidates.Where(entry => entry.Name == name).ToArray();
        if (exact.Length > 0)
            candidates = exact;

        // A conflicting service or category stays unresolved.
        var matches = candidates.Select(entry => (entry.Service, entry.Category)).Distinct().ToArray();
        return matches.Length == 1
            ? new CookieCatalogHint(matches[0].Service, matches[0].Category, corroborated.Length > 0, SourceUrl)
            : null;
    }

    private static Entry? CreateEntry(string service, JsonElement row)
    {
        var name = row.GetProperty("cookie").GetString()?.Trim();
        var category = row.GetProperty("category").GetString()?.Trim();
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(category))
            return null;

        var rawDomain = row.GetProperty("domain").GetString()?.Trim() ?? "";
        var domain = NormalizeDomain(rawDomain);
        // Skip entries with annotations or lists we cannot interpret safely.
        if (rawDomain.Length > 0 && domain is null)
            return null;

        Regex? pattern = null;
        if (row.GetProperty("wildcardMatch").GetString() == "1")
        {
            var glob = name;
            if (!glob.Contains('*') && glob[^1] is '_' or '-' or '.')
                glob += "*";

            if (glob.Count(character => character != '*') >= 4 && glob.Contains('*'))
            {
                pattern = new Regex(@"\A" + Regex.Escape(glob).Replace(@"\*", ".+", StringComparison.Ordinal) + @"\z",
                    RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
            }
        }

        return new Entry(service, name, category, domain, pattern);
    }

    private static string? NormalizeDomain(string value)
    {
        var domain = value.Trim();
        const string thirdParty = " (3rd party)";
        if (domain.EndsWith(thirdParty, StringComparison.OrdinalIgnoreCase))
            domain = domain[..^thirdParty.Length];

        domain = domain.Trim('.').ToLowerInvariant();
        return domain.Contains('.') && Uri.CheckHostName(domain) == UriHostNameType.Dns ? domain : null;
    }

    private static bool MatchesDomain(string? observed, string expected) =>
        observed == expected || observed?.EndsWith("." + expected, StringComparison.Ordinal) == true;

    private sealed record Entry(string Service, string Name, string Category, string? Domain, Regex? Pattern);
}
