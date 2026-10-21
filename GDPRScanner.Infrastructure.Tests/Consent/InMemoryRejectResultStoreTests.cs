using GDPRScanner.Infrastructure.Storage.Consent;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Application.Models.Consent;

namespace GDPRScanner.Infrastructure.Tests.Consent;

/// <summary>
/// Verifies scan isolation, scenario outcomes, cancellation and stable stored evidence.
/// </summary>
public class InMemoryRejectResultStoreTests
{
    private static RejectAnalysisResult Result(Guid id, RejectScenarioStatus status) => new()
    {
        ScanId = id,
        Scenario = new RejectScanResult { Status = status, RejectionMethod = RejectionMethod.SettingsFlow, ErrorMessage = status.ToString() },
        Comparison = status == RejectScenarioStatus.Completed ? new RejectComparisonResult() : null
    };

    [Fact]
    public async Task Get_UnknownScan_ReturnsNull() =>
        Assert.Null(await new InMemoryRejectResultStore().GetAsync(Guid.NewGuid()));

    [Theory]
    [InlineData(RejectScenarioStatus.NotAttempted)]
    [InlineData(RejectScenarioStatus.ControlMissing)]
    [InlineData(RejectScenarioStatus.InteractionFailed)]
    [InlineData(RejectScenarioStatus.ObservationFailed)]
    [InlineData(RejectScenarioStatus.Completed)]
    public async Task Save_PreservesStatusAndComparisonAvailability(RejectScenarioStatus status)
    {
        var store = new InMemoryRejectResultStore();
        var original = Result(Guid.NewGuid(), status);
        await store.SaveAsync(original);
        var saved = await store.GetAsync(original.ScanId);
        Assert.NotNull(saved);
        Assert.Equal(original.ScanId, saved.ScanId);
        Assert.Equal(status, saved.Scenario.Status);
        Assert.Equal(RejectionMethod.SettingsFlow, saved.Scenario.RejectionMethod);
        Assert.Equal(original.Scenario.ErrorMessage, saved.Scenario.ErrorMessage);
        Assert.Equal(status == RejectScenarioStatus.Completed, saved.Comparison is not null);
    }

    [Fact]
    public async Task Save_ReplacesOnlyMatchingScan()
    {
        var store = new InMemoryRejectResultStore();
        var first = Result(Guid.NewGuid(), RejectScenarioStatus.ControlMissing);
        var other = Result(Guid.NewGuid(), RejectScenarioStatus.InteractionFailed);
        await store.SaveAsync(first);
        await store.SaveAsync(other);
        await store.SaveAsync(Result(first.ScanId, RejectScenarioStatus.Completed));
        Assert.Equal(RejectScenarioStatus.Completed, (await store.GetAsync(first.ScanId))!.Scenario.Status);
        Assert.Equal(RejectScenarioStatus.InteractionFailed, (await store.GetAsync(other.ScanId))!.Scenario.Status);
    }

    [Fact]
    public async Task Save_InputCollectionsCannotChangeStoredEvidence()
    {
        var store = new InMemoryRejectResultStore();
        var cookie = new CookieObservation("choice", "example.com", "/", true, false, "Lax", null, ConsentState.Rejected);
        var request = new NetworkRequestObservation("https://example.com/event", "example.com", "fetch", ConsentState.Rejected);
        var cookies = new List<CookieObservation> { cookie };
        var requests = new List<NetworkRequestObservation> { request };
        var result = new RejectAnalysisResult
        {
            ScanId = Guid.NewGuid(),
            Scenario = new RejectScanResult { Status = RejectScenarioStatus.Completed, Cookies = cookies, NetworkRequests = requests },
            Comparison = new RejectComparisonResult { AddedCookies = cookies, AddedRequests = requests }
        };
        await store.SaveAsync(result);
        cookies.Clear();
        requests.Clear();
        var saved = await store.GetAsync(result.ScanId);
        Assert.NotNull(saved);
        Assert.Same(cookie, Assert.Single(saved.Scenario.Cookies));
        Assert.Same(request, Assert.Single(saved.Scenario.NetworkRequests));
        Assert.Same(cookie, Assert.Single(saved.Comparison!.AddedCookies));
        Assert.Same(request, Assert.Single(saved.Comparison.AddedRequests));
        Assert.Throws<NotSupportedException>(() => ((IList<CookieObservation>)saved.Scenario.Cookies).Clear());
    }

    [Fact]
    public async Task Save_Cancelled_DoesNotOverwriteResult()
    {
        var store = new InMemoryRejectResultStore();
        var result = Result(Guid.NewGuid(), RejectScenarioStatus.Completed);
        await store.SaveAsync(result);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            store.SaveAsync(Result(result.ScanId, RejectScenarioStatus.ControlMissing), cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.GetAsync(result.ScanId, cancellation.Token));
        Assert.Equal(RejectScenarioStatus.Completed, (await store.GetAsync(result.ScanId))!.Scenario.Status);
    }

    [Theory]
    [InlineData(RejectScenarioStatus.Completed, false)]
    [InlineData(RejectScenarioStatus.ControlMissing, true)]
    public async Task Save_InconsistentComparison_IsRejected(RejectScenarioStatus status, bool hasComparison)
    {
        var store = new InMemoryRejectResultStore();
        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(new RejectAnalysisResult
        {
            ScanId = Guid.NewGuid(),
            Scenario = new RejectScanResult { Status = status },
            Comparison = hasComparison ? new RejectComparisonResult() : null
        }));
    }
}
