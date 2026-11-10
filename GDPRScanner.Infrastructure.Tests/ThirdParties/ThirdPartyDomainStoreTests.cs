using GDPRScanner.Domain.Entities.ThirdParties;
using GDPRScanner.Domain.Enums.Consent;

using GDPRScanner.Infrastructure.Storage.ThirdParties;

namespace GDPRScanner.Infrastructure.Tests.ThirdParties;

public class ThirdPartyDomainStoreTests
{
    private static ThirdPartyDomainObservation Domain(string hostname) =>
        new(hostname, ConsentState.BeforeConsent, 1, 0);

    [Fact]
    public async Task MissingAndSavedEmptySummaries_AreDistinguishable()
    {
        var store = new InMemoryThirdPartyDomainStore();
        var id = Guid.NewGuid();
        Assert.Null(await store.GetAsync(id));
        await store.SaveAsync(id, []);
        var saved = await store.GetAsync(id);
        Assert.NotNull(saved);
        Assert.Empty(saved);
    }

    [Fact]
    public async Task Save_CopiesTheCollection_AndPreventsReadersFromChangingIt()
    {
        var store = new InMemoryThirdPartyDomainStore();
        var id = Guid.NewGuid();
        var original = Domain("vendor.example");
        var input = new List<ThirdPartyDomainObservation> { original };
        await store.SaveAsync(id, input);
        input.Clear();

        var saved = await store.GetAsync(id);
        Assert.NotNull(saved);
        Assert.Same(original, Assert.Single(saved));
        Assert.Throws<NotSupportedException>(() => ((ICollection<ThirdPartyDomainObservation>)saved).Clear());
        Assert.Single((await store.GetAsync(id))!);
    }

    [Fact]
    public async Task SavingAnotherScanOrReplacingASummary_DoesNotChangePreviousSnapshots()
    {
        var store = new InMemoryThirdPartyDomainStore();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        await store.SaveAsync(firstId, [Domain("first.example")]);
        var original = await store.GetAsync(firstId);
        await store.SaveAsync(secondId, [Domain("second.example")]);
        await store.SaveAsync(firstId, []);

        Assert.Equal("first.example", Assert.Single(original!).Domain);
        Assert.Equal("second.example", Assert.Single((await store.GetAsync(secondId))!).Domain);
        Assert.Empty((await store.GetAsync(firstId))!);
    }

    [Fact]
    public async Task CancelledSave_DoesNotReplaceSavedEvidence_AndCancelledReadIsPropagated()
    {
        var store = new InMemoryThirdPartyDomainStore();
        var id = Guid.NewGuid();
        await store.SaveAsync(id, [Domain("vendor.example")]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.SaveAsync(id, [], cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.GetAsync(id, cancellation.Token));
        Assert.Equal("vendor.example", Assert.Single((await store.GetAsync(id))!).Domain);
    }
}
