using GDPRScanner.Application.Abstractions.Domains;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Domain.Enums.Domains;
using GDPRScanner.Domain.Enums.Network;

namespace GDPRScanner.Application.Services.Network;

public sealed class NetworkPartyClassifier(IDomainPartyClassifier domains) : INetworkPartyClassifier
{
    public NetworkPartyType Classify(string? requestUrl, string? finalPageUrl)
    {
        // Non-HTTP(S) URLs and IP addresses do not provide a registrable request domain.
        if (!Uri.TryCreate(requestUrl, UriKind.Absolute, out var request)
            || request.Scheme is not ("http" or "https") || request.HostNameType != UriHostNameType.Dns)
            return NetworkPartyType.Unknown;

        // IdnHost gives the shared resolver the hostname only, without ports, paths or query strings.
        return domains.Classify(request.IdnHost, finalPageUrl) switch
        {
            DomainPartyType.FirstParty => NetworkPartyType.FirstParty,
            DomainPartyType.ThirdParty => NetworkPartyType.ThirdParty,
            _ => NetworkPartyType.Unknown
        };
    }
}
