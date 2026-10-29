using GDPRScanner.Domain.Enums.Network;

namespace GDPRScanner.Application.Abstractions.Network;

public interface INetworkPartyClassifier
{
    // Compare a request URL with the final main page after redirects, not with its originating iframe.
    NetworkPartyType Classify(string? requestUrl, string? finalPageUrl);
}
