namespace GDPRScanner.Domain.Entities.ThirdParties;

/// <summary>
/// A deliberately identified service and the domain roots configured for it.
/// The application registry owns matching; this model does not guess from observed requests.
/// </summary>
public sealed class KnownService
{
    public string Name { get; }
    public string Category { get; }
    public IReadOnlyCollection<string> Domains { get; }

    public KnownService(string name, string category, IEnumerable<string> domains)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentNullException.ThrowIfNull(domains);

        // Copy the configured roots so callers cannot change a shared registry entry
        // by modifying the collection supplied to this constructor.
        var domainRoots = domains.Select(domain =>
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(domain);
            return domain.Trim();
        }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (domainRoots.Length == 0)
            throw new ArgumentException("A known service must have at least one matching domain.", nameof(domains));

        Name = name;
        Category = category;
        Domains = Array.AsReadOnly(domainRoots);
    }
}
