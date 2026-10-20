using GDPRScanner.Infrastructure.Storage.Consent;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Consent;

namespace GDPRScanner.Infrastructure.Tests.Consent;

public class InMemoryConsentObservationStoreTests
{
    [Fact]
    public async Task GetAsync_UnknownScan_ReturnsNull()
    {
        var store = new InMemoryConsentObservationStore();
        Assert.Null(await store.GetAsync(Guid.NewGuid()));
    }

    [Theory]
    [InlineData(ConsentDetectionStatus.Detected)]
    [InlineData(ConsentDetectionStatus.NotDetected)]
    [InlineData(ConsentDetectionStatus.Failed)]
    public async Task SaveAsync_PreservesObservationIncludingStatusAndEvidence(
        ConsentDetectionStatus status)
    {
        var store = new InMemoryConsentObservationStore();
        var observation = new ConsentObservation
        {
            ScanId = Guid.NewGuid(),
            SourcePageUrl = "https://example.com",
            DetectionStatus = status,
            AcceptControlDetected = status == ConsentDetectionStatus.Detected,
            RejectControlDetected = status == ConsentDetectionStatus.Detected,
            ErrorMessage = status == ConsentDetectionStatus.Failed ? "Detection failed" : null
        };

        await store.SaveAsync(observation);

        // The immutable observation retains its ID, timestamp, flags and error details.
        Assert.Same(observation, await store.GetAsync(observation.ScanId));
    }

    [Fact]
    public async Task SaveAsync_DifferentScans_RemainIndependent()
    {
        var store = new InMemoryConsentObservationStore();
        var first = new ConsentObservation { ScanId = Guid.NewGuid() };
        var second = new ConsentObservation { ScanId = Guid.NewGuid() };
        await store.SaveAsync(first);
        await store.SaveAsync(second);

        Assert.Same(first, await store.GetAsync(first.ScanId));
        Assert.Same(second, await store.GetAsync(second.ScanId));
    }

    [Fact]
    public async Task SaveAsync_SameScan_ReplacesOnlyThatScanObservation()
    {
        var store = new InMemoryConsentObservationStore();
        var first = new ConsentObservation { ScanId = Guid.NewGuid() };
        var replacement = new ConsentObservation
        {
            ScanId = first.ScanId,
            DetectionStatus = ConsentDetectionStatus.Detected
        };
        await store.SaveAsync(first);
        await store.SaveAsync(replacement);

        Assert.Same(replacement, await store.GetAsync(first.ScanId));
    }

    [Fact]
    public async Task SaveAsync_Cancelled_DoesNotReplaceSavedObservation()
    {
        var store = new InMemoryConsentObservationStore();
        var original = new ConsentObservation { ScanId = Guid.NewGuid() };
        await store.SaveAsync(original);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.SaveAsync(
            new ConsentObservation { ScanId = original.ScanId }, cancellation.Token));
        Assert.Same(original, await store.GetAsync(original.ScanId));
    }

    [Fact]
    public async Task GetAsync_Cancelled_PropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new InMemoryConsentObservationStore().GetAsync(Guid.NewGuid(), cancellation.Token));
    }

    [Fact]
    public async Task SaveAsync_NullObservation_IsRejected()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            new InMemoryConsentObservationStore().SaveAsync(null!));
    }
}
