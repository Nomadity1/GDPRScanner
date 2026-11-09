namespace GDPRScanner.Domain.Enums.Network;

// Describes the request domain's relationship to the main page, not whether the request is tracking.
public enum NetworkPartyType
{
    // A missing classification must never be interpreted as FirstParty.
    Unknown = 0,
    FirstParty = 1,
    ThirdParty = 2
}
