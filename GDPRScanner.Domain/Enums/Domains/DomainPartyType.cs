namespace GDPRScanner.Domain.Enums.Domains;

// A domain relationship shared by cookie and network classification; it says nothing about tracking purpose.
public enum DomainPartyType
{
    Unknown = 0,
    FirstParty = 1,
    ThirdParty = 2
}
