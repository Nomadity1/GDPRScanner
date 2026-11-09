using GDPRScanner.Domain.Entities.ThirdParties;

namespace GDPRScanner.Application.Abstractions.ThirdParties;

public interface IKnownThirdPartyServiceRegistry
{
    KnownService? Find(string? hostname);
}
