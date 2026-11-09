namespace GDPRScanner.Application.Models.ThirdParties;

// Describes a service listed in the curated registry, not the purpose or legality
// of an individual request. Unknown services are represented by no match.
public sealed record KnownThirdPartyService(string Name, string Category);
