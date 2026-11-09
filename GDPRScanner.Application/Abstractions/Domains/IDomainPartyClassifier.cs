using GDPRScanner.Domain.Enums.Domains;

namespace GDPRScanner.Application.Abstractions.Domains;

public interface IDomainPartyClassifier
{
    // Supply an observed hostname and the final main-page URL, never the URL of an iframe.
    DomainPartyType Classify(string? observedDomain, string? finalPageUrl);
}
