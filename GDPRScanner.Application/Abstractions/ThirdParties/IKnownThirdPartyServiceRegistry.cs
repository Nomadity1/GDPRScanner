using GDPRScanner.Application.Models.ThirdParties;

namespace GDPRScanner.Application.Abstractions.ThirdParties;

public interface IKnownThirdPartyServiceRegistry
{
    KnownThirdPartyService? Find(string? hostname);
}
