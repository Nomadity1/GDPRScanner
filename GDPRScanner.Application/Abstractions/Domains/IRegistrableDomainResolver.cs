namespace GDPRScanner.Application.Abstractions.Domains;

// Shared by cookie and network domain classification.
public interface IRegistrableDomainResolver
{
    // Return the normalized registrable domain, or null if it cannot be determined.
    // This is a domain-boundary lookup, not DNS resolution or the scanner's URL safety check.
    string? GetRegistrableDomain(string? hostname);
}
