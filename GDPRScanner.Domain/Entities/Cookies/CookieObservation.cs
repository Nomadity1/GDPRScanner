using GDPRScanner.Domain.Enums.Consent;
namespace GDPRScanner.Domain.Entities.Cookies;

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
    public CookieObservation(
        string name,
        string domain,
        string path,
        bool secure,
        bool httpOnly,
        string? sameSite,
        DateTime? expiresAtUtc,
        ConsentState consentState)
    {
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
    }
}
