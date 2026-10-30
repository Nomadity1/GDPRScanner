namespace GDPRScanner.Domain.Enums.Cookies;

// Describes how a cookie domain relates to the scanned page, not the cookie's purpose.
public enum CookiePartyType
{
    // Use Unknown until a classifier has enough information; never assume FirstParty by default.
    Unknown = 0,
    FirstParty = 1,
    ThirdParty = 2
}
