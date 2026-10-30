using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;
namespace GDPRScanner.Domain.Entities.Cookies;

// <summary>
// Describes a a cookie observed during a scan. This is the raw observation;
// classification and compliance assessment are separate.
public sealed class CookieObservation
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Name { get; private set; }
    public string Domain { get; private set; }
    public string Path { get; private set; }
    public bool Secure { get; private set; }
    public bool HttpOnly { get; private set; }
    public string? SameSite { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }
    public ConsentState ConsentState { get; private set; }

    // Store classification separately from consent state. The classifier will supply this in a later TT.
    public CookiePartyType PartyType { get; private set; }
    public CookieObservation(
        string name,
        string domain,
        string path,
        bool secure,
        bool httpOnly,
        string? sameSite,
        DateTime? expiresAtUtc,
        ConsentState consentState,
        CookiePartyType partyType = CookiePartyType.Unknown)
    {
        // Name, domain, and path are required to identify the cookie.
        // Other properties are optional.
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentNullException.ThrowIfNull(path);
        Name = name;
        Domain = domain;
        Path = path;
        Secure = secure;
        HttpOnly = httpOnly;
        SameSite = sameSite;
        ExpiresAtUtc = expiresAtUtc;
        ConsentState = consentState;
        // Existing callers remain valid and produce Unknown until classification is integrated.
        PartyType = partyType;
    }
}
