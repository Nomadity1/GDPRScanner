using GDPRScanner.Infrastructure.Security;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Security;

public class BrowserRequestGuardTests
{
    private static Mock<IRoute> Route()
    {
        var request = new Mock<IRequest>();
        request.SetupGet(x => x.Url).Returns("https://example.com/script.js");
        var route = new Mock<IRoute>();
        route.SetupGet(x => x.Request).Returns(request.Object);
        return route;
    }

    [Fact]
    public async Task ResponseDisposalFailsAfterFulfill_DoesNotAbortAlreadyHandledRoute()
    {
        var route = Route();
        var response = new Mock<IAPIResponse>();
        response.SetupGet(x => x.Status).Returns(200);
        response.SetupGet(x => x.Headers).Returns(new Dictionary<string, string>());
        response.Setup(x => x.DisposeAsync()).ThrowsAsync(new PlaywrightException("Request context disposed"));
        route.Setup(x => x.FetchAsync(It.IsAny<RouteFetchOptions>())).ReturnsAsync(response.Object);
        route.Setup(x => x.FulfillAsync(It.IsAny<RouteFulfillOptions>())).Returns(Task.CompletedTask);
        // A second route action would reproduce the debugger exception from the screenshot.
        route.Setup(x => x.AbortAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("Route is already handled!"));

        await new BrowserRequestGuard(_ => Task.FromResult(true), 1000).HandleAsync(route.Object);

        route.Verify(x => x.FulfillAsync(It.IsAny<RouteFulfillOptions>()), Times.Once);
        route.Verify(x => x.AbortAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task FulfillFailsBeforeCompletion_StillAbortsThePendingRequest()
    {
        var route = Route();
        var response = new Mock<IAPIResponse>();
        response.SetupGet(x => x.Status).Returns(200);
        response.SetupGet(x => x.Headers).Returns(new Dictionary<string, string>());
        route.Setup(x => x.FetchAsync(It.IsAny<RouteFetchOptions>())).ReturnsAsync(response.Object);
        route.Setup(x => x.FulfillAsync(It.IsAny<RouteFulfillOptions>())).ThrowsAsync(new PlaywrightException("Fulfill failed"));
        route.Setup(x => x.AbortAsync("failed")).Returns(Task.CompletedTask);

        await new BrowserRequestGuard(_ => Task.FromResult(true), 1000).HandleAsync(route.Object);

        route.Verify(x => x.AbortAsync("failed"), Times.Once);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecoveryAbort_WhenRouteAlreadyCompleted_DoesNotThrowOrRetry(bool cancelled)
    {
        var route = Route();
        using var cts = new CancellationTokenSource();
        if (cancelled) cts.Cancel();
        route.Setup(x => x.FetchAsync(It.IsAny<RouteFetchOptions>())).ThrowsAsync(new PlaywrightException("Request failed"));
        route.Setup(x => x.AbortAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("Route is already handled!"));

        await new BrowserRequestGuard(_ => cancelled ? Task.FromCanceled<bool>(cts.Token) : Task.FromResult(true),
            1000, cancellationToken: cts.Token).HandleAsync(route.Object);

        route.Verify(x => x.AbortAsync(cancelled ? "aborted" : "failed"), Times.Once);
        route.Verify(x => x.FulfillAsync(It.IsAny<RouteFulfillOptions>()), Times.Never);
        route.Verify(x => x.ContinueAsync(It.IsAny<RouteContinueOptions>()), Times.Never);
    }

    [Fact]
    public async Task BlockedAddress_IsStillAbortedWithoutFetchingOrContinuing()
    {
        var route = Route();
        route.Setup(x => x.AbortAsync("blockedbyclient")).Returns(Task.CompletedTask);

        await new BrowserRequestGuard(_ => Task.FromResult(false), 1000).HandleAsync(route.Object);

        route.Verify(x => x.AbortAsync("blockedbyclient"), Times.Once);
        route.Verify(x => x.FetchAsync(It.IsAny<RouteFetchOptions>()), Times.Never);
        route.Verify(x => x.FulfillAsync(It.IsAny<RouteFulfillOptions>()), Times.Never);
        route.Verify(x => x.ContinueAsync(It.IsAny<RouteContinueOptions>()), Times.Never);
    }

    [Fact]
    public async Task RecoveryAbort_DoesNotHideUnrelatedInvalidOperationErrors()
    {
        var route = Route();
        route.Setup(x => x.FetchAsync(It.IsAny<RouteFetchOptions>())).ThrowsAsync(new PlaywrightException("Request failed"));
        route.Setup(x => x.AbortAsync("failed")).ThrowsAsync(new InvalidOperationException("Different programming error"));
        var guard = new BrowserRequestGuard(_ => Task.FromResult(true), 1000);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => guard.HandleAsync(route.Object));
        Assert.Equal("Different programming error", error.Message);
    }
}
