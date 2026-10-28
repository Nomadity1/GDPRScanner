namespace GDPRScanner.Domain.Enums.Consent;

// Enum describing the consent state of a cookie or network request in relation to user consent interactions on a website
public enum ConsentState
{
    BeforeConsent,
    Rejected,
    Accepted,
    NotAttempted,
    Unknown
}
